using FSSystem.Config;
using FSSystem.Exceptions;
using FSSystem.Helper;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 上传文件的类别，用于选择扩展名白名单与大小上限
public enum FileCategory
{
    // 图片类，仅允许常见位图格式
    Image = 1,

    // 文档类，仅允许 PDF
    Document = 2,

    // 任意允许类型，图片与 PDF 均可
    Any = 3,
}

// 保存成功后的文件元信息
public class StoredFile
{
    // 用户上传的原始文件名
    public string OriginalFileName { get; set; } = string.Empty;

    // 服务端生成的随机文件名
    public string StoredFileName { get; set; } = string.Empty;

    // 相对于存储根目录的路径，统一使用正斜杠
    public string RelativePath { get; set; } = string.Empty;

    // 扩展名，小写并带点
    public string FileType { get; set; } = string.Empty;

    // 文件字节数
    public long FileSize { get; set; }

    // 文件内容的 SHA-256
    public string FileHash { get; set; } = string.Empty;
}

// 文件存储服务：负责类型白名单、大小限制、随机命名与摘要计算
public class FileStorageService
{
    // 文件存储配置
    private readonly FileStorageOptions _options;

    // 存储根目录的绝对路径
    private readonly string _rootPath;

    // 允许的图片扩展名
    private readonly HashSet<string> _imageExtensions;

    // 允许的文档扩展名
    private readonly HashSet<string> _documentExtensions;

    public FileStorageService(IOptions<FileStorageOptions> options, IWebHostEnvironment environment)
    {
        _options = options.Value;
        _rootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, _options.RootPath));
        _imageExtensions = new HashSet<string>(_options.ImageExtensions.Select(item => item.ToLowerInvariant()), StringComparer.OrdinalIgnoreCase);
        _documentExtensions = new HashSet<string>(_options.DocumentExtensions.Select(item => item.ToLowerInvariant()), StringComparer.OrdinalIgnoreCase);
    }

    // 存储根目录绝对路径，供系统信息展示
    public string RootPath => _rootPath;

    // 仅校验文件类型、大小与内容，不写入磁盘
    public async Task ValidateAsync(IFormFile? file, FileCategory category, CancellationToken cancellationToken = default)
    {
        _ = await PrepareAsync(file, category, cancellationToken);
    }

    // 校验并保存上传文件，返回规范化后的文件元信息
    public async Task<StoredFile> SaveAsync(IFormFile? file, FileCategory category, CancellationToken cancellationToken = default)
    {
        var prepared = await PrepareAsync(file, category, cancellationToken);

        var storedName = HashHelper.CreateRandomHex(16) + prepared.Extension;
        var folder = IsDocument(prepared.Extension) ? "documents" : "images";
        var month = DateTime.UtcNow.ToString("yyyyMM");
        var directory = Path.Combine(_rootPath, folder, month);
        Directory.CreateDirectory(directory);

        var fullPath = Path.Combine(directory, storedName);
        try
        {
            await File.WriteAllBytesAsync(fullPath, prepared.Bytes, cancellationToken);
        }
        catch
        {
            // 写文件中途失败或取消时，调用方还拿不到路径，必须在存储层清掉半成品
            try
            {
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch
            {
                // 删除失败不覆盖原始写入异常
            }

            throw;
        }

        return new StoredFile
        {
            OriginalFileName = prepared.OriginalFileName,
            StoredFileName = storedName,
            RelativePath = $"{folder}/{month}/{storedName}",
            FileType = prepared.Extension,
            FileSize = prepared.Bytes.Length,
            FileHash = prepared.FileHash,
        };
    }

    // 校验文件并读入内存，供保存与预校验复用
    private async Task<PreparedFile> PrepareAsync(IFormFile? file, FileCategory category, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            throw new BusinessException("请选择需要上传的文件", FSSystem.Enum.ResponseCode.FileMissing);
        }

        // 原始文件名只保留文件名部分，去掉路径分隔符与控制字符
        var originalName = NormalizeFileName(file.FileName);
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        ValidateExtension(extension, category);

        var maxBytes = IsDocument(extension) ? _options.MaxDocumentBytes : _options.MaxImageBytes;
        if (file.Length > maxBytes)
        {
            throw new BusinessException($"文件大小超过限制，最大 {maxBytes / 1024 / 1024} MB", FSSystem.Enum.ResponseCode.FileTooLarge);
        }

        // 读取到内存后校验文件头，防止仅修改扩展名绕过白名单
        await using var source = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        await source.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        if (!IsFileContentValid(extension, bytes))
        {
            throw new BusinessException("文件内容与扩展名不匹配", FSSystem.Enum.ResponseCode.InvalidFileContent);
        }

        return new PreparedFile
        {
            OriginalFileName = originalName,
            Extension = extension,
            Bytes = bytes,
            FileHash = HashHelper.Sha256Hex(bytes),
        };
    }

    // 通过校验的文件内容
    private sealed class PreparedFile
    {
        // 用户上传的原始文件名
        public string OriginalFileName { get; init; } = string.Empty;

        // 小写扩展名
        public string Extension { get; init; } = string.Empty;

        // 文件字节内容
        public byte[] Bytes { get; init; } = Array.Empty<byte>();

        // 文件 SHA-256
        public string FileHash { get; init; } = string.Empty;
    }

    // 打开已保存文件用于下载，路径必须位于存储根目录内
    public (Stream Stream, string Extension) OpenRead(string relativePath)
    {
        var fullPath = ResolvePath(relativePath);
        if (!File.Exists(fullPath))
        {
            throw new BusinessException("文件不存在或已被删除", FSSystem.Enum.ResponseCode.FileMissing);
        }

        return (File.OpenRead(fullPath), Path.GetExtension(fullPath).ToLowerInvariant());
    }

    // 重新计算已保存文件的 SHA-256，文件缺失时返回空
    public async Task<string?> TryComputeHashAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        try
        {
            var fullPath = ResolvePath(relativePath);
            if (!File.Exists(fullPath))
            {
                return null;
            }

            await using var stream = File.OpenRead(fullPath);
            return await HashHelper.Sha256HexAsync(stream, cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    // 删除已保存文件，用于替换或清理场景
    public void Delete(string relativePath)
    {
        try
        {
            var fullPath = ResolvePath(relativePath);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 文件删除失败不影响主流程，仅忽略
        }
    }

    // 统计存储目录下的文件总数
    public int CountFiles()
    {
        if (!Directory.Exists(_rootPath))
        {
            return 0;
        }

        return Directory.EnumerateFiles(_rootPath, "*", SearchOption.AllDirectories).Count();
    }

    // 把相对路径转换为绝对路径，并阻止越权访问其他目录
    public string ResolvePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new BusinessException("文件路径不能为空", FSSystem.Enum.ResponseCode.InvalidInput);
        }

        var cleaned = relativePath.Replace('\\', '/').TrimStart('/');
        if (cleaned.Contains("..", StringComparison.Ordinal))
        {
            throw new BusinessException("非法的文件路径", FSSystem.Enum.ResponseCode.InvalidInput);
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, cleaned));
        if (!fullPath.StartsWith(_rootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(fullPath, _rootPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException("非法的文件路径", FSSystem.Enum.ResponseCode.InvalidInput);
        }

        return fullPath;
    }

    // 规范化上传文件名，去掉路径与控制字符并限制长度
    private static string NormalizeFileName(string? fileName)
    {
        var name = Path.GetFileName(fileName ?? string.Empty);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BusinessException("文件名不合法", FSSystem.Enum.ResponseCode.InvalidInput);
        }

        var cleaned = new string(name.Where(character => !char.IsControl(character) && character != '"' && character != '<' && character != '>' && character != '|').ToArray());
        if (cleaned.Length == 0 || cleaned.Length > 200)
        {
            throw new BusinessException("文件名长度不合法", FSSystem.Enum.ResponseCode.InvalidInput);
        }

        return cleaned;
    }

    // 校验扩展名是否在对应白名单内
    private void ValidateExtension(string extension, FileCategory category)
    {
        var allowedImage = _imageExtensions.Contains(extension);
        var allowedDocument = _documentExtensions.Contains(extension);

        var allowed = category switch
        {
            FileCategory.Image => allowedImage,
            FileCategory.Document => allowedDocument,
            _ => allowedImage || allowedDocument,
        };

        if (!allowed)
        {
            throw new BusinessException("不支持的文件类型，仅允许图片或 PDF 文件", FSSystem.Enum.ResponseCode.InvalidFileType);
        }
    }

    // 判断扩展名是否属于文档类
    private bool IsDocument(string extension)
    {
        return _documentExtensions.Contains(extension);
    }

    // 按文件头校验真实内容，防止伪造扩展名
    private static bool IsFileContentValid(string extension, byte[] bytes)
    {
        if (bytes.Length < 8)
        {
            return false;
        }

        // WebP 需要读取到第 12 字节，长度不足时直接判为不合法
        if (extension == ".webp" && bytes.Length < 12)
        {
            return false;
        }

        return extension switch
        {
            ".jpg" or ".jpeg" => bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".png" => bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
            ".webp" => bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
                        && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P',
            ".pdf" => bytes[0] == '%' && bytes[1] == 'P' && bytes[2] == 'D' && bytes[3] == 'F',
            _ => false,
        };
    }
}

using System.Collections;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 备份服务：导出一致性数据快照与附件文件，并提供完整性校验（不执行实际恢复）
public class BackupService
{
    // 备份记录仓储
    private readonly BackupRepository _backupRepository;

    // 备份数据导出仓储
    private readonly BackupDataRepository _backupDataRepository;

    // 文件存储服务，用于定位与读取附件
    private readonly FileStorageService _fileStorage;

    // 审计日志服务
    private readonly AuditService _auditService;

    // 备份配置
    private readonly BackupOptions _options;

    // 备份目录绝对路径
    private readonly string _backupDirectory;

    // 备份 JSON 序列化选项
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = false };

    public BackupService(BackupRepository backupRepository, BackupDataRepository backupDataRepository,
        FileStorageService fileStorage, AuditService auditService, IOptions<BackupOptions> options, IWebHostEnvironment environment)
    {
        _backupRepository = backupRepository;
        _backupDataRepository = backupDataRepository;
        _fileStorage = fileStorage;
        _auditService = auditService;
        _options = options.Value;
        _backupDirectory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, _options.Directory));
    }

    // 执行一次全量备份：一致性数据快照写入 data.json，附件与报告文件一并打包进 ZIP
    public async Task<long> CreateAsync(long adminId, string? adminName, CancellationToken cancellationToken = default)
    {
        var record = new BackupRecord
        {
            BackupName = string.Empty,
            BackupType = BackupType.Full,
            Success = false,
            CreatedBy = adminId,
            CreatedAt = DateTime.UtcNow,
        };

        var fullPath = string.Empty;
        var createdFile = false;

        try
        {
            Directory.CreateDirectory(_backupDirectory);
            var data = await _backupDataRepository.ExportAllAsync(cancellationToken);

            // 只允许清理本次成功以 CreateNew 创建的文件，命名碰撞时重试而不是删除已有文件
            var (newPath, fileStream) = CreateUniqueBackupFile();
            fullPath = newPath;
            record.BackupName = Path.GetFileName(newPath);
            createdFile = true;

            await using (fileStream)
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            {
                var dataEntry = archive.CreateEntry("data.json", CompressionLevel.Optimal);
                await using (var dataStream = dataEntry.Open())
                {
                    await JsonSerializer.SerializeAsync(dataStream, data, SerializerOptions, cancellationToken);
                }

                foreach (var file in EnumerateReferencedFiles(data))
                {
                    var sourcePath = _fileStorage.ResolvePath(file.RelativePath);
                    if (!File.Exists(sourcePath))
                    {
                        throw new IOException($"备份中止：附件文件缺失 {file.RelativePath}");
                    }

                    var entry = archive.CreateEntry("files/" + file.RelativePath, CompressionLevel.Optimal);
                    await using var entryStream = entry.Open();
                    var actualHash = await CopyFileWithHashAsync(sourcePath, entryStream, cancellationToken);

                    // 写入包内的同时核对内容摘要，附件在快照后损坏或被替换时立即失败
                    if (!HashHelper.FixedTimeEquals(actualHash, file.FileHash))
                    {
                        throw new IOException($"备份中止：附件内容摘要与数据库记录不一致 {file.RelativePath}");
                    }
                }
            }

            await using (var verifyStream = File.OpenRead(fullPath))
            {
                record.Checksum = await HashHelper.Sha256HexAsync(verifyStream, cancellationToken);
            }

            record.FilePath = fullPath;
            record.FileSize = new FileInfo(fullPath).Length;
            record.Success = true;
            await _backupRepository.AddAsync(record, cancellationToken);

            await _auditService.SuccessAsync(adminId, adminName, "CREATE_BACKUP", "System", "Backup", record.Id.ToString(),
                $"完成全量备份 {record.BackupName}，含数据与附件文件，大小 {record.FileSize} 字节");
        }
        catch (Exception ex)
        {
            if (createdFile && File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }

            record.Success = false;
            record.ErrorMessage = MaskHelper.Text(ex.Message, 500);
            await _backupRepository.AddAsync(record, cancellationToken);
            await _auditService.FailAsync(adminId, adminName, "CREATE_BACKUP", "System", "Backup", null, ex.Message, "BACKUP_FAILED");
            throw new BusinessException("备份失败：" + record.ErrorMessage, FSSystem.Enum.ResponseCode.InternalError);
        }

        return record.Id;
    }

    // 以 CreateNew 创建唯一备份文件，遇到同名文件时换随机名重试
    private (string Path, FileStream Stream) CreateUniqueBackupFile()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var backupName = $"backup-{DateTime.UtcNow:yyyyMMddHHmmss}-{HashHelper.CreateRandomHex(4)}.zip";
            var fullPath = Path.Combine(_backupDirectory, backupName);
            try
            {
                var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                return (fullPath, stream);
            }
            catch (IOException) when (File.Exists(fullPath))
            {
                // 同名文件已存在，生成新的随机名继续尝试
            }
        }

        throw new IOException("无法创建唯一的备份文件，请稍后重试");
    }

    // 查询最近的备份记录
    public async Task<List<BackupDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var items = await _backupRepository.ListAsync(50, cancellationToken);
        foreach (var item in items)
        {
            item.BackupTypeText = EnumText.BackupType(item.BackupType);
        }

        return items;
    }

    // 校验备份 ZIP 的校验和、数据结构以及每个附件文件的内容摘要，不执行实际恢复
    public async Task VerifyAsync(long backupId, long adminId, string? adminName, CancellationToken cancellationToken = default)
    {
        var record = await _backupRepository.FindAsync(backupId, true, cancellationToken)
            ?? throw BusinessException.NotFound("备份记录不存在");

        if (!record.Success || string.IsNullOrWhiteSpace(record.FilePath))
        {
            throw BusinessException.Conflict("该备份未成功生成文件，无法验证");
        }

        var fullPath = Path.GetFullPath(record.FilePath);
        if (!fullPath.StartsWith(_backupDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw BusinessException.Forbidden("备份文件路径不在允许的目录内");
        }

        if (!File.Exists(fullPath))
        {
            record.IntegrityVerified = false;
            record.IntegrityVerifiedAt = null;
            await _backupRepository.UpdateAsync(record, cancellationToken);
            throw BusinessException.NotFound("备份文件已丢失");
        }

        await using var fileStream = File.OpenRead(fullPath);
        var checksum = await HashHelper.Sha256HexAsync(fileStream, cancellationToken);
        if (!HashHelper.FixedTimeEquals(checksum, record.Checksum))
        {
            record.RestoreVerified = false;
            record.RestoreVerifiedAt = null;
            record.IntegrityVerified = false;
            record.IntegrityVerifiedAt = null;
            await _backupRepository.UpdateAsync(record, cancellationToken);
            throw BusinessException.Conflict("备份文件校验和不一致，文件可能被篡改");
        }

        fileStream.Position = 0;
        try
        {
            using var archive = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: true);
            var dataEntry = archive.GetEntry("data.json")
                ?? throw BusinessException.Conflict("备份包缺少 data.json");

            List<(string RelativePath, string FileHash)> expectedFiles;
            using (var dataStream = dataEntry.Open())
            using (var document = await JsonDocument.ParseAsync(dataStream, cancellationToken: cancellationToken))
            {
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    throw BusinessException.Conflict("备份数据格式不正确");
                }

                expectedFiles = ReadExpectedFiles(document.RootElement);
            }

            // 逐个附件核对内容摘要，避免“包还在但文件被替换”
            foreach (var expected in expectedFiles)
            {
                var entry = archive.GetEntry("files/" + expected.RelativePath)
                    ?? throw BusinessException.Conflict($"备份包缺少附件文件 {expected.RelativePath}");

                await using var entryStream = entry.Open();
                var entryHash = await HashHelper.Sha256HexAsync(entryStream, cancellationToken);
                if (!HashHelper.FixedTimeEquals(entryHash, expected.FileHash))
                {
                    throw BusinessException.Conflict($"备份包中附件内容摘要不一致：{expected.RelativePath}");
                }
            }
        }
        catch (InvalidDataException)
        {
            record.IntegrityVerified = false;
            record.IntegrityVerifiedAt = null;
            await _backupRepository.UpdateAsync(record, cancellationToken);
            throw BusinessException.Conflict("备份文件不是有效的 ZIP 归档");
        }

        // 完整性校验通过只标记完整性，不把结果标记为“恢复验证”
        record.IntegrityVerified = true;
        record.IntegrityVerifiedAt = DateTime.UtcNow;
        record.RestoreVerified = false;
        record.RestoreVerifiedAt = null;
        await _backupRepository.UpdateAsync(record, cancellationToken);

        await _auditService.SuccessAsync(adminId, adminName, "VERIFY_BACKUP", "System", "Backup", backupId.ToString(),
            "备份完整性校验通过（数据与附件一致），未执行实际恢复");
    }

    // 边复制文件边计算 SHA-256，用于核对附件是否与数据库记录一致
    private static async Task<string> CopyFileWithHashAsync(string sourcePath, Stream destination, CancellationToken cancellationToken)
    {
        await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[81920];
        int read;

        while ((read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            hash.AppendData(buffer, 0, read);
            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    // 从备份数据 JSON 中读取附件类表的文件路径与摘要
    private static List<(string RelativePath, string FileHash)> ReadExpectedFiles(JsonElement root)
    {
        var result = new List<(string, string)>();

        foreach (var tableName in new[] { "SubjectQualifications", "StageAttachments", "InspectionReports" })
        {
            if (!root.TryGetProperty(tableName, out var rows) || rows.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var row in rows.EnumerateArray())
            {
                if (row.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var path = row.TryGetProperty("FilePath", out var pathElement) ? pathElement.GetString() : null;
                var hash = row.TryGetProperty("FileHash", out var hashElement) ? hashElement.GetString() : null;
                if (!string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(hash))
                {
                    result.Add((path, hash));
                }
            }
        }

        return result;
    }

    // 枚举备份数据中引用到的附件文件路径与摘要，去重后返回
    private static IEnumerable<(string RelativePath, string FileHash)> EnumerateReferencedFiles(IReadOnlyDictionary<string, object?> data)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tableName in new[] { "SubjectQualifications", "StageAttachments", "InspectionReports" })
        {
            if (!data.TryGetValue(tableName, out var value) || value is not IEnumerable rows)
            {
                continue;
            }

            foreach (var row in rows)
            {
                (string RelativePath, string FileHash)? file = row switch
                {
                    SubjectQualification qualification => (qualification.FilePath, qualification.FileHash),
                    StageAttachment attachment => (attachment.FilePath, attachment.FileHash),
                    InspectionReport report => (report.FilePath, report.FileHash),
                    _ => null,
                };

                if (file.HasValue && seen.Add(file.Value.RelativePath))
                {
                    yield return file.Value;
                }
            }
        }
    }
}

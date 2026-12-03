namespace FSSystem.Entity;

public class StageAttachment
{
    // 主键
    public long Id { get; set; }

    // 环节记录
    public long StageRecordId { get; set; }

    // 用户上传原名
    public string OriginalFileName { get; set; } = null!;

    // 服务端随机名
    public string StoredFileName { get; set; } = null!;

    // 相对存储路径
    public string FilePath { get; set; } = null!;

    // 扩展名，白名单
    public string FileType { get; set; } = null!;

    // 字节数
    public long FileSize { get; set; }

    // 文件 SHA-256，纳入快照
    public string FileHash { get; set; } = null!;

    // 上传时间
    public DateTime UploadedAt { get; set; }
}

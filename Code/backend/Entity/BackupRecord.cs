using FSSystem.Enums;

namespace FSSystem.Entity;

public class BackupRecord
{
    // 主键
    public long Id { get; set; }

    // 备份文件名
    public string BackupName { get; set; } = null!;

    // 1全量（当前仅开放全量）
    public BackupType BackupType { get; set; } = BackupType.Full;

    // 备份路径，仅 ADMIN 可见，失败时可空
    public string? FilePath { get; set; }

    // 大小，失败时可空
    public long? FileSize { get; set; }

    // 备份文件 SHA-256，失败时可空
    public string? Checksum { get; set; }

    // 是否成功
    public bool Success { get; set; }

    // 失败原因
    public string? ErrorMessage { get; set; }

    // 是否完成恢复验证
    public bool RestoreVerified { get; set; }

    // 恢复验证时间
    public DateTime? RestoreVerifiedAt { get; set; }

    // 是否完成完整性校验
    public bool IntegrityVerified { get; set; }

    // 完整性校验时间
    public DateTime? IntegrityVerifiedAt { get; set; }

    // 操作人
    public long CreatedBy { get; set; }

    // 备份时间
    public DateTime CreatedAt { get; set; }
}

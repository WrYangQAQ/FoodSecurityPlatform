using FSSystem.Enums;

namespace FSSystem.Entity;

public class AuditLog
{
    // 主键
    public long Id { get; set; }

    // 操作人，匿名扫码可空，无外键
    public long? UserId { get; set; }

    // 操作人名称快照
    public string? Username { get; set; }

    // LOGIN/CREATE_BATCH/ADD_STAGE/VERIFY/RECALL…
    public string Action { get; set; } = null!;

    // 所属模块
    public string Module { get; set; } = null!;

    // 目标类型
    public string? TargetType { get; set; }

    // 目标 Id
    public string? TargetId { get; set; }

    // 0成功 1失败 2拒绝访问 3参数错误
    public AuditResult Result { get; set; }

    // 失败错误码
    public string? ErrorCode { get; set; }

    // 详情，写入前脱敏
    public string? Detail { get; set; }

    // IP
    public string? Ip { get; set; }

    // UA
    public string? UserAgent { get; set; }

    // 操作时间
    public DateTime CreatedAt { get; set; }
}

namespace FSSystem.Enums;

public enum AuditResult : byte
{
    // 成功
    Success = 0,
    // 失败
    Failed = 1,
    // 拒绝访问
    Forbidden = 2,
    // 参数错误
    InvalidParameter = 3,
}

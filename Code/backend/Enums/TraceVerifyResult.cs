namespace FSSystem.Enums;

public enum TraceVerifyResult : byte
{
    // 未校验
    NotVerified = 0,
    // 链完整
    Valid = 1,
    // 链异常
    InvalidChain = 2,
    // 码无效
    InvalidCode = 3,
}

using FSSystem.Enums;

namespace FSSystem.Entity;

public class QueryRecord
{
    // 主键
    public long Id { get; set; }

    // 弱关联，无外键
    public long? TraceCodeId { get; set; }

    // 弱关联，无外键
    public long? BatchId { get; set; }

    // 输入码 SHA-256，追查无效码
    public string? InputCodeHash { get; set; }

    // 脱敏展示，如 FT****89
    public string? InputCodeMasked { get; set; }

    // 查询 IP
    public string? QueryIp { get; set; }

    // UA
    public string? UserAgent { get; set; }

    // 0未校验 1链完整 2链异常 3码无效
    public TraceVerifyResult VerifyResult { get; set; }

    // 查询时间
    public DateTime QueryTime { get; set; }
}

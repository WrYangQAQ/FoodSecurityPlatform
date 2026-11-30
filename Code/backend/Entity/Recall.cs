using FSSystem.Enums;

namespace FSSystem.Entity;

public class Recall
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 召回编号
    public string RecallNo { get; set; } = null!;

    // 召回原因
    public string Reason { get; set; } = null!;

    // 1一般 2严重 3紧急
    public RecallLevel Level { get; set; }

    // 0进行中 1已完成
    public RecallStatus Status { get; set; }

    // 发起人，REGULATOR
    public long CreatedBy { get; set; }

    // 发起时间
    public DateTime CreatedAt { get; set; }

    // 完成时间
    public DateTime? CompletedAt { get; set; }
}

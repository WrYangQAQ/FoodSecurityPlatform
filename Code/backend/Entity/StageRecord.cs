using FSSystem.Enums;

namespace FSSystem.Entity;

public class StageRecord
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 1种植养殖 2施肥用药 3加工 4仓储 5物流
    public StageType StageType { get; set; }

    // 环节发生时间
    public DateTime RecordTime { get; set; }

    // 录入人
    public long OperatorUserId { get; set; }

    // 录入主体
    public long OperatorSubjectId { get; set; }

    // 当前业务结构化数据
    public string PayloadJson { get; set; } = null!;

    // 0草稿 1已存证
    public StageRecordStatus Status { get; set; }

    // 更正记录指向被更正原记录
    public long? CorrectsRecordId { get; set; }

    // 备注
    public string? Remark { get; set; }

    // 录入时间
    public DateTime CreatedAt { get; set; }
}

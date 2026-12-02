using FSSystem.Enums;

namespace FSSystem.Entity;

public class BatchParticipant
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 参与主体
    public long SubjectId { get; set; }

    // 1农户 2加工企业 3仓储 4物流 5检测机构 6销售
    public BatchParticipantRole RoleInBatch { get; set; }

    // 0待授权 1已授权 2已撤销
    public BatchParticipantStatus Status { get; set; }

    // 授权人
    public long? AuthorizedBy { get; set; }

    // 授权时间
    public DateTime? AuthorizedAt { get; set; }

    // 撤销时间
    public DateTime? RevokedAt { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }
}

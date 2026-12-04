using FSSystem.Enums;

namespace FSSystem.Entity;

public class HashChainRecord
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 批次内链序号，从 1 开始
    public int SeqNo { get; set; }

    // 1批次创建 2环节记录 3检测报告 4报告核验 5召回创建 6召回完成
    public ChainBusinessType BizType { get; set; }

    // 对应业务记录 Id，多态关联
    public long BizId { get; set; }

    // 存证编号
    public string EvidenceNo { get; set; } = null!;

    // 本条存证的不可变规范化快照
    public string CanonicalPayload { get; set; } = null!;

    // 规范化规则版本
    public int PayloadVersion { get; set; } = 1;

    // 块摘要输入格式版本
    public int HashFormatVersion { get; set; } = 1;

    // SHA-256(CanonicalPayload)
    public string PayloadHash { get; set; } = null!;

    // 上一条 BlockHash；创世为 64 个 0
    public string PrevHash { get; set; } = null!;

    // 按 HashFormatVersion 计算的块摘要
    public string BlockHash { get; set; } = null!;

    // 写入人
    public long CreatedBy { get; set; }

    // 写入时间
    public DateTime CreatedAt { get; set; }
}

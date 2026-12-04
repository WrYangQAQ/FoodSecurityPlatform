using FSSystem.Enums;

namespace FSSystem.DTO;

// 哈希链存证记录
public class ChainRecordDto
{
    // 存证 Id
    public long Id { get; set; }

    // 批次 Id
    public long BatchId { get; set; }

    // 链内序号
    public int SeqNo { get; set; }

    // 业务类型值
    public ChainBusinessType BizType { get; set; }

    // 业务类型文字
    public string BizTypeText { get; set; } = string.Empty;

    // 业务记录 Id
    public long BizId { get; set; }

    // 存证编号
    public string EvidenceNo { get; set; } = string.Empty;

    // 规范化快照
    public string CanonicalPayload { get; set; } = string.Empty;

    // 快照摘要
    public string PayloadHash { get; set; } = string.Empty;

    // 上一条块摘要
    public string PrevHash { get; set; } = string.Empty;

    // 本条块摘要
    public string BlockHash { get; set; } = string.Empty;

    // 写入人名称
    public string CreatedByName { get; set; } = string.Empty;

    // 写入时间
    public DateTime CreatedAt { get; set; }
}

// 批次哈希链摘要
public class ChainSummaryDto
{
    // 批次 Id
    public long BatchId { get; set; }

    // 存证条数
    public int RecordCount { get; set; }

    // 首条块摘要
    public string? HeadHash { get; set; }

    // 链尾块摘要
    public string? TailHash { get; set; }

    // 最新存证编号
    public string? LastEvidenceNo { get; set; }

    // 最新存证时间
    public DateTime? LastRecordedAt { get; set; }
}

// 哈希链校验报告
public class ChainVerifyReportDto
{
    // 批次 Id
    public long BatchId { get; set; }

    // 哈希链自身是否完整
    public bool ChainValid { get; set; }

    // 业务数据与快照是否一致
    public bool BusinessValid { get; set; }

    // 是否实际校验了文件内容
    public bool FilesChecked { get; set; }

    // 存证总条数
    public int RecordCount { get; set; }

    // 链尾摘要
    public string? TailHash { get; set; }

    // 校验时间
    public DateTime CheckedAt { get; set; }

    // 逐条校验结果
    public IReadOnlyList<ChainRecordCheckDto> Records { get; set; } = Array.Empty<ChainRecordCheckDto>();

    // 汇总说明
    public IReadOnlyList<string> Messages { get; set; } = Array.Empty<string>();
}

// 单条存证校验结果
public class ChainRecordCheckDto
{
    // 存证 Id
    public long Id { get; set; }

    // 链内序号
    public int SeqNo { get; set; }

    // 业务类型值
    public ChainBusinessType BizType { get; set; }

    // 业务类型文字
    public string BizTypeText { get; set; } = string.Empty;

    // 存证编号
    public string EvidenceNo { get; set; } = string.Empty;

    // 存证编号是否与批次、序号推导结果一致
    public bool EvidenceNoValid { get; set; }

    // 快照摘要是否正确
    public bool PayloadHashValid { get; set; }

    // 块摘要是否正确
    public bool BlockHashValid { get; set; }

    // 序号与前后链接是否连续
    public bool LinkValid { get; set; }

    // 业务数据是否与快照一致
    public bool BusinessValid { get; set; }

    // 该条记录的说明
    public string? Message { get; set; }
}

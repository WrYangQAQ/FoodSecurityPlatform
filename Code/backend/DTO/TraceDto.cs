using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 溯源码信息
public class TraceCodeDto
{
    // 溯源码 Id
    public long Id { get; set; }

    // 批次 Id
    public long BatchId { get; set; }

    // 溯源码
    public string Code { get; set; } = string.Empty;

    // 二维码内容
    public string QrContent { get; set; } = string.Empty;

    // 状态值
    public TraceCodeStatus Status { get; set; }

    // 状态文字
    public string StatusText { get; set; } = string.Empty;

    // 生成时间
    public DateTime CreatedAt { get; set; }
}

// 溯源码批量生成请求
public class TraceCodeGenerateRequest
{
    // 生成数量
    [Range(1, 500, ErrorMessage = "单次最多生成 500 个溯源码")]
    public int Count { get; set; } = 1;
}

// 消费者扫码查询结果
public class TraceViewDto
{
    // 溯源码
    public string Code { get; set; } = string.Empty;

    // 溯源码状态文字
    public string CodeStatusText { get; set; } = string.Empty;

    // 批次号
    public string BatchNo { get; set; } = string.Empty;

    // 产品名称
    public string ProductName { get; set; } = string.Empty;

    // 产品规格
    public string? Spec { get; set; }

    // 分类名称
    public string CategoryName { get; set; } = string.Empty;

    // 生产主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 产地
    public string Origin { get; set; } = string.Empty;

    // 生产日期
    public DateOnly ProductionDate { get; set; }

    // 保质期至
    public DateOnly? ExpiryDate { get; set; }

    // 数量
    public decimal Quantity { get; set; }

    // 单位
    public string Unit { get; set; } = string.Empty;

    // 校验结果值
    public TraceVerifyResult VerifyResult { get; set; }

    // 校验结果文字
    public string VerifyResultText { get; set; } = string.Empty;

    // 哈希链是否完整
    public bool ChainValid { get; set; }

    // 业务数据与存证快照是否一致
    public bool BusinessValid { get; set; }

    // 校验结论说明，供扫码页直接展示
    public string VerifyMessage { get; set; } = string.Empty;

    // 存证条数
    public int EvidenceCount { get; set; }

    // 链尾摘要前 16 位
    public string? TailHashShort { get; set; }

    // 查询时间
    public DateTime QueriedAt { get; set; }

    // 检测报告摘要
    public IReadOnlyList<InspectionSummaryDto> Inspections { get; set; } = Array.Empty<InspectionSummaryDto>();

    // 召回信息
    public RecallBriefDto? Recall { get; set; }

    // 全流程时间线
    public IReadOnlyList<TimelineItemDto> Timeline { get; set; } = Array.Empty<TimelineItemDto>();
}

// 时间线节点
public class TimelineItemDto
{
    // 环节类型值
    public StageType StageType { get; set; }

    // 环节类型文字
    public string StageTypeText { get; set; } = string.Empty;

    // 环节发生时间
    public DateTime RecordTime { get; set; }

    // 操作主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 操作人姓名，公开查询时脱敏
    public string? OperatorNameMasked { get; set; }

    // 环节业务数据
    public JsonElement? Payload { get; set; }

    // 备注
    public string? Remark { get; set; }

    // 是否更正记录
    public bool IsCorrection { get; set; }

    // 附件列表
    public IReadOnlyList<TraceAttachmentDto> Attachments { get; set; } = Array.Empty<TraceAttachmentDto>();

    // 存证编号
    public string? EvidenceNo { get; set; }

    // 块摘要前 16 位
    public string? BlockHashShort { get; set; }
}

// 公开查询中的附件信息，不暴露下载地址
public class TraceAttachmentDto
{
    // 文件原名
    public string FileName { get; set; } = string.Empty;

    // 扩展名
    public string FileType { get; set; } = string.Empty;

    // 文件摘要前 12 位
    public string FileHashShort { get; set; } = string.Empty;
}

// 检测报告摘要
public class InspectionSummaryDto
{
    // 报告 Id
    public long Id { get; set; }

    // 报告编号
    public string ReportNo { get; set; } = string.Empty;

    // 报告名称
    public string ReportName { get; set; } = string.Empty;

    // 检测机构名称
    public string AgencyName { get; set; } = string.Empty;

    // 检测时间
    public DateTime InspectedAt { get; set; }

    // 检测结论值
    public InspectionConclusion Conclusion { get; set; }

    // 检测结论文字
    public string ConclusionText { get; set; } = string.Empty;

    // 核验状态值
    public ReportVerifyStatus VerifyStatus { get; set; }

    // 核验状态文字
    public string VerifyStatusText { get; set; } = string.Empty;
}

// 召回简要信息
public class RecallBriefDto
{
    // 召回 Id
    public long Id { get; set; }

    // 召回编号
    public string RecallNo { get; set; } = string.Empty;

    // 召回原因
    public string Reason { get; set; } = string.Empty;

    // 召回级别值
    public RecallLevel Level { get; set; }

    // 召回级别文字
    public string LevelText { get; set; } = string.Empty;

    // 召回状态值
    public RecallStatus Status { get; set; }

    // 召回状态文字
    public string StatusText { get; set; } = string.Empty;

    // 发起时间
    public DateTime CreatedAt { get; set; }

    // 完成时间
    public DateTime? CompletedAt { get; set; }
}

// 查询记录信息
public class QueryRecordDto
{
    // 记录 Id
    public long Id { get; set; }

    // 脱敏后的输入码
    public string? InputCodeMasked { get; set; }

    // 批次 Id
    public long? BatchId { get; set; }

    // 校验结果值
    public TraceVerifyResult VerifyResult { get; set; }

    // 校验结果文字
    public string VerifyResultText { get; set; } = string.Empty;

    // 查询 IP
    public string? QueryIp { get; set; }

    // 查询时间
    public DateTime QueryTime { get; set; }
}

// 查询记录筛选条件
public class QueryRecordQuery : PageQuery
{
    // 校验结果筛选
    public TraceVerifyResult? VerifyResult { get; set; }

    // 批次筛选
    public long? BatchId { get; set; }

    // 开始时间
    public DateTime? StartTime { get; set; }

    // 结束时间
    public DateTime? EndTime { get; set; }
}

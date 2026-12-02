using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 批次登记请求
public class BatchCreateRequest
{
    // 产品 Id
    [Range(1, long.MaxValue, ErrorMessage = "请选择产品")]
    public long ProductId { get; set; }

    // 批次号，留空时由系统生成
    [StringLength(50)]
    public string? BatchNo { get; set; }

    // 生产日期
    [Required(ErrorMessage = "请选择生产日期")]
    public DateOnly? ProductionDate { get; set; }

    // 保质期至
    public DateOnly? ExpiryDate { get; set; }

    // 数量
    [Range(0.01, 999999999, ErrorMessage = "数量必须大于 0")]
    public decimal Quantity { get; set; }

    // 单位
    [Required(ErrorMessage = "请输入计量单位")]
    [StringLength(10, MinimumLength = 1)]
    public string Unit { get; set; } = string.Empty;

    // 本批次产地，留空时使用产品默认产地
    [StringLength(255)]
    public string? OriginSnapshot { get; set; }
}

// 批次信息
public class BatchDto
{
    // 批次 Id
    public long Id { get; set; }

    // 批次号
    public string BatchNo { get; set; } = string.Empty;

    // 产品 Id
    public long ProductId { get; set; }

    // 产品名称
    public string ProductName { get; set; } = string.Empty;

    // 产品规格
    public string? Spec { get; set; }

    // 分类名称
    public string CategoryName { get; set; } = string.Empty;

    // 生产主体 Id
    public long SubjectId { get; set; }

    // 生产主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 生产日期
    public DateOnly ProductionDate { get; set; }

    // 保质期至
    public DateOnly? ExpiryDate { get; set; }

    // 数量
    public decimal Quantity { get; set; }

    // 单位
    public string Unit { get; set; } = string.Empty;

    // 批次产地快照
    public string OriginSnapshot { get; set; } = string.Empty;

    // 创建人名称
    public string CreatedByName { get; set; } = string.Empty;

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 环节记录数量
    public int StageCount { get; set; }

    // 存证数量
    public int EvidenceCount { get; set; }

    // 溯源码数量
    public int TraceCodeCount { get; set; }

    // 是否存在进行中的召回
    public bool Recalling { get; set; }

    // 是否曾经召回并已完成
    public bool RecalledHistory { get; set; }
}

// 批次详情
public class BatchDetailDto
{
    // 批次基本信息
    public BatchDto Batch { get; set; } = new();

    // 参与主体列表
    public IReadOnlyList<ParticipantDto> Participants { get; set; } = Array.Empty<ParticipantDto>();

    // 哈希链摘要
    public ChainSummaryDto Chain { get; set; } = new();

    // 检测报告摘要列表
    public IReadOnlyList<InspectionSummaryDto> Inspections { get; set; } = Array.Empty<InspectionSummaryDto>();

    // 最近一次召回信息
    public RecallBriefDto? Recall { get; set; }
}

// 批次查询条件
public class BatchQuery : PageQuery
{
    // 批次号或产品名称关键字
    [StringLength(100)]
    public string? Keyword { get; set; }

    // 产品筛选
    public long? ProductId { get; set; }

    // 生产主体筛选
    public long? SubjectId { get; set; }

    // 是否只看存在进行中召回的批次
    public bool? Recalling { get; set; }
}

// 批次参与主体信息
public class ParticipantDto
{
    // 参与记录 Id
    public long Id { get; set; }

    // 主体 Id
    public long SubjectId { get; set; }

    // 主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 主体类型值
    public SubjectType SubjectType { get; set; }

    // 主体类型文字
    public string SubjectTypeText { get; set; } = string.Empty;

    // 在批次中承担的角色值
    public BatchParticipantRole RoleInBatch { get; set; }

    // 在批次中承担的角色文字
    public string RoleInBatchText { get; set; } = string.Empty;

    // 授权状态值
    public BatchParticipantStatus Status { get; set; }

    // 授权状态文字
    public string StatusText { get; set; } = string.Empty;

    // 授权时间
    public DateTime? AuthorizedAt { get; set; }

    // 撤销时间
    public DateTime? RevokedAt { get; set; }
}

// 新增批次参与主体请求
public class ParticipantAddRequest
{
    // 参与主体 Id
    [Range(1, long.MaxValue, ErrorMessage = "请选择参与主体")]
    public long SubjectId { get; set; }

    // 在批次中承担的角色
    [Required(ErrorMessage = "请选择参与角色")]
    [EnumDataType(typeof(BatchParticipantRole), ErrorMessage = "参与角色不合法")]
    public BatchParticipantRole RoleInBatch { get; set; }
}

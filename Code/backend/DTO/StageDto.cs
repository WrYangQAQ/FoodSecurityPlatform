using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 环节记录新增请求
public class StageRecordCreateRequest
{
    // 所属批次
    [Range(1, long.MaxValue, ErrorMessage = "请选择批次")]
    public long BatchId { get; set; }

    // 环节类型
    [Required(ErrorMessage = "请选择环节类型")]
    public StageType StageType { get; set; }

    // 环节发生时间
    [Required(ErrorMessage = "请选择环节发生时间")]
    public DateTime? RecordTime { get; set; }

    // 环节业务数据的 JSON 文本
    [Required(ErrorMessage = "请填写环节数据")]
    [StringLength(20000, MinimumLength = 2, ErrorMessage = "环节数据不能超过 20000 个字符")]
    public string PayloadJson { get; set; } = string.Empty;

    // 备注
    [StringLength(500)]
    public string? Remark { get; set; }

    // 更正的原记录 Id，普通录入时为空
    public long? CorrectsRecordId { get; set; }

    // 是否创建后立即提交存证
    public bool Submit { get; set; }
}

// 环节草稿修改请求
public class StageRecordUpdateRequest
{
    // 环节类型
    public StageType? StageType { get; set; }

    // 环节发生时间
    public DateTime? RecordTime { get; set; }

    // 环节业务数据 JSON
    [StringLength(20000)]
    public string? PayloadJson { get; set; }

    // 备注
    [StringLength(500)]
    public string? Remark { get; set; }
}

// 环节记录信息
public class StageRecordDto
{
    // 记录 Id
    public long Id { get; set; }

    // 批次 Id
    public long BatchId { get; set; }

    // 环节类型值
    public StageType StageType { get; set; }

    // 环节类型文字
    public string StageTypeText { get; set; } = string.Empty;

    // 环节发生时间
    public DateTime RecordTime { get; set; }

    // 录入人 Id
    public long OperatorUserId { get; set; }

    // 录入人姓名，公开接口中为脱敏值
    public string OperatorName { get; set; } = string.Empty;

    // 录入主体 Id
    public long OperatorSubjectId { get; set; }

    // 录入主体名称
    public string OperatorSubjectName { get; set; } = string.Empty;

    // 环节业务数据
    public JsonElement? Payload { get; set; }

    // 环节业务数据原文
    public string PayloadJson { get; set; } = string.Empty;

    // 记录状态值
    public StageRecordStatus Status { get; set; }

    // 记录状态文字
    public string StatusText { get; set; } = string.Empty;

    // 更正的原记录 Id
    public long? CorrectsRecordId { get; set; }

    // 备注
    public string? Remark { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 附件列表
    public IReadOnlyList<StageAttachmentDto> Attachments { get; set; } = Array.Empty<StageAttachmentDto>();

    // 对应存证信息，草稿为空
    public StageEvidenceDto? Evidence { get; set; }
}

// 环节附件信息
public class StageAttachmentDto
{
    // 附件 Id
    public long Id { get; set; }

    // 上传原名
    public string OriginalFileName { get; set; } = string.Empty;

    // 扩展名
    public string FileType { get; set; } = string.Empty;

    // 文件大小
    public long FileSize { get; set; }

    // 文件摘要前 12 位
    public string FileHashShort { get; set; } = string.Empty;

    // 上传时间
    public DateTime UploadedAt { get; set; }

    // 下载地址
    public string DownloadUrl { get; set; } = string.Empty;
}

// 环节记录对应存证信息
public class StageEvidenceDto
{
    // 存证编号
    public string EvidenceNo { get; set; } = string.Empty;

    // 链内序号
    public int SeqNo { get; set; }

    // 块摘要
    public string BlockHash { get; set; } = string.Empty;

    // 写入时间
    public DateTime CreatedAt { get; set; }
}

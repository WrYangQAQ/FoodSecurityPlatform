using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 召回发起请求
public class RecallCreateRequest
{
    // 需要召回的批次
    [Range(1, long.MaxValue, ErrorMessage = "请选择批次")]
    public long BatchId { get; set; }

    // 召回原因
    [Required(ErrorMessage = "请输入召回原因")]
    [StringLength(500, MinimumLength = 5, ErrorMessage = "召回原因长度需在 5~500 个字符之间")]
    public string Reason { get; set; } = string.Empty;

    // 召回级别
    [Required(ErrorMessage = "请选择召回级别")]
    public RecallLevel Level { get; set; }

    // 是否同时给批次参与主体的账号发送站内通知
    public bool NotifyParticipants { get; set; } = true;
}

// 召回单详情
public class RecallDto
{
    // 召回 Id
    public long Id { get; set; }

    // 批次 Id
    public long BatchId { get; set; }

    // 批次号
    public string BatchNo { get; set; } = string.Empty;

    // 产品名称
    public string ProductName { get; set; } = string.Empty;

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

    // 发起人名称
    public string CreatedByName { get; set; } = string.Empty;

    // 发起时间
    public DateTime CreatedAt { get; set; }

    // 完成时间
    public DateTime? CompletedAt { get; set; }

    // 通知数量，列表接口不加载通知详情
    public int NotificationCount { get; set; }

    // 通知记录
    public IReadOnlyList<RecallNotificationDto> Notifications { get; set; } = Array.Empty<RecallNotificationDto>();
}

// 召回通知记录
public class RecallNotificationDto
{
    // 通知 Id
    public long Id { get; set; }

    // 召回 Id
    public long RecallId { get; set; }

    // 通知对象类型值
    public NotificationTargetType TargetType { get; set; }

    // 通知对象类型文字
    public string TargetTypeText { get; set; } = string.Empty;

    // 站内通知接收人账号
    public string? TargetUserName { get; set; }

    // 外部渠道联系方式，脱敏输出
    public string? TargetContactMasked { get; set; }

    // 通知渠道值
    public NotificationChannel Channel { get; set; }

    // 通知渠道文字
    public string ChannelText { get; set; } = string.Empty;

    // 通知内容
    public string NotifyContent { get; set; } = string.Empty;

    // 发送状态值
    public NotificationStatus NotifyStatus { get; set; }

    // 发送状态文字
    public string NotifyStatusText { get; set; } = string.Empty;

    // 通知时间
    public DateTime? NotifiedAt { get; set; }

    // 已读时间
    public DateTime? ReadAt { get; set; }
}

// 召回单查询条件
public class RecallQuery : PageQuery
{
    // 批次筛选
    public long? BatchId { get; set; }

    // 状态筛选
    public RecallStatus? Status { get; set; }

    // 级别筛选
    public RecallLevel? Level { get; set; }

    // 批次号或召回编号关键字
    [StringLength(100)]
    public string? Keyword { get; set; }
}

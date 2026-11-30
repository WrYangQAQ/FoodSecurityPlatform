using FSSystem.Enums;

namespace FSSystem.Entity;

public class RecallNotification
{
    // 主键
    public long Id { get; set; }

    // 召回单
    public long RecallId { get; set; }

    // 1企业 2经销商 3消费者
    public NotificationTargetType TargetType { get; set; }

    // 站内通知目标
    public long? TargetUserId { get; set; }

    // 外部渠道联系方式
    public string? TargetContact { get; set; }

    // 1站内 2短信 3邮件
    public NotificationChannel Channel { get; set; } = NotificationChannel.InApp;

    // 通知内容
    public string NotifyContent { get; set; } = null!;

    // 0待发 1已发 2失败
    public NotificationStatus NotifyStatus { get; set; }

    // 通知时间
    public DateTime? NotifiedAt { get; set; }

    // 站内已读时间
    public DateTime? ReadAt { get; set; }
}

using FSSystem.Enums;

namespace FSSystem.Helper;

// 枚举中文名称转换，接口统一输出可读文字，避免前端重复维护字典
public static class EnumText
{
    // 账号状态文字
    public static string UserStatus(UserStatus value) => value switch
    {
        Enums.UserStatus.PendingReview => "待审核",
        Enums.UserStatus.Active => "正常",
        Enums.UserStatus.Disabled => "已禁用",
        Enums.UserStatus.Locked => "已锁定",
        _ => "未知",
    };

    // 主体类型文字
    public static string SubjectType(Enums.SubjectType value) => value switch
    {
        Enums.SubjectType.Farmer => "农户",
        Enums.SubjectType.Enterprise => "生产企业",
        Enums.SubjectType.InspectionAgency => "检测机构",
        _ => "未知",
    };

    // 主体审核状态文字
    public static string SubjectAuditStatus(Enums.SubjectAuditStatus value) => value switch
    {
        Enums.SubjectAuditStatus.Pending => "待审核",
        Enums.SubjectAuditStatus.Approved => "审核通过",
        Enums.SubjectAuditStatus.Rejected => "审核驳回",
        _ => "未知",
    };

    // 批次内角色文字
    public static string BatchParticipantRole(BatchParticipantRole value) => value switch
    {
        Enums.BatchParticipantRole.Farmer => "农户",
        Enums.BatchParticipantRole.Processor => "加工企业",
        Enums.BatchParticipantRole.Warehouse => "仓储",
        Enums.BatchParticipantRole.Logistics => "物流",
        Enums.BatchParticipantRole.InspectionAgency => "检测机构",
        Enums.BatchParticipantRole.Seller => "销售",
        _ => "未知",
    };

    // 批次授权状态文字
    public static string BatchParticipantStatus(BatchParticipantStatus value) => value switch
    {
        Enums.BatchParticipantStatus.Pending => "待授权",
        Enums.BatchParticipantStatus.Authorized => "已授权",
        Enums.BatchParticipantStatus.Revoked => "已撤销",
        _ => "未知",
    };

    // 环节类型文字
    public static string StageType(StageType value) => value switch
    {
        Enums.StageType.Farming => "种植养殖",
        Enums.StageType.AgriculturalInput => "施肥用药",
        Enums.StageType.Processing => "加工",
        Enums.StageType.Storage => "仓储",
        Enums.StageType.Logistics => "物流",
        _ => "未知",
    };

    // 环节记录状态文字
    public static string StageRecordStatus(StageRecordStatus value) => value switch
    {
        Enums.StageRecordStatus.Draft => "草稿",
        Enums.StageRecordStatus.Recorded => "已存证",
        _ => "未知",
    };

    // 存证业务类型文字
    public static string ChainBusinessType(ChainBusinessType value) => value switch
    {
        Enums.ChainBusinessType.BatchCreated => "批次创建",
        Enums.ChainBusinessType.StageRecord => "环节记录",
        Enums.ChainBusinessType.InspectionReport => "检测报告",
        Enums.ChainBusinessType.ReportVerification => "报告核验",
        Enums.ChainBusinessType.RecallCreated => "召回创建",
        Enums.ChainBusinessType.RecallCompleted => "召回完成",
        _ => "未知",
    };

    // 溯源校验结果文字
    public static string TraceVerifyResult(Enums.TraceVerifyResult value) => value switch
    {
        Enums.TraceVerifyResult.NotVerified => "未校验",
        Enums.TraceVerifyResult.Valid => "哈希链完整",
        Enums.TraceVerifyResult.InvalidChain => "哈希链异常",
        Enums.TraceVerifyResult.InvalidCode => "溯源码无效",
        _ => "未知",
    };

    // 溯源码状态文字
    public static string TraceCodeStatus(Enums.TraceCodeStatus value) => value switch
    {
        Enums.TraceCodeStatus.Inactive => "未激活",
        Enums.TraceCodeStatus.Active => "已激活",
        _ => "未知",
    };

    // 检测结论文字
    public static string InspectionConclusion(Enums.InspectionConclusion value) => value switch
    {
        Enums.InspectionConclusion.Pending => "待判定",
        Enums.InspectionConclusion.Qualified => "合格",
        Enums.InspectionConclusion.Unqualified => "不合格",
        _ => "未知",
    };

    // 报告核验状态文字
    public static string ReportVerifyStatus(Enums.ReportVerifyStatus value) => value switch
    {
        Enums.ReportVerifyStatus.Pending => "待核验",
        Enums.ReportVerifyStatus.Approved => "核验通过",
        Enums.ReportVerifyStatus.Rejected => "核验驳回",
        _ => "未知",
    };

    // 召回级别文字
    public static string RecallLevel(Enums.RecallLevel value) => value switch
    {
        Enums.RecallLevel.General => "一般",
        Enums.RecallLevel.Serious => "严重",
        Enums.RecallLevel.Urgent => "紧急",
        _ => "未知",
    };

    // 召回状态文字
    public static string RecallStatus(Enums.RecallStatus value) => value switch
    {
        Enums.RecallStatus.InProgress => "进行中",
        Enums.RecallStatus.Completed => "已完成",
        _ => "未知",
    };

    // 通知对象类型文字
    public static string NotificationTargetType(NotificationTargetType value) => value switch
    {
        Enums.NotificationTargetType.Enterprise => "企业",
        Enums.NotificationTargetType.Distributor => "经销商",
        Enums.NotificationTargetType.Consumer => "消费者",
        _ => "未知",
    };

    // 通知渠道文字
    public static string NotificationChannel(NotificationChannel value) => value switch
    {
        Enums.NotificationChannel.InApp => "站内",
        Enums.NotificationChannel.Sms => "短信",
        Enums.NotificationChannel.Email => "邮件",
        _ => "未知",
    };

    // 通知状态文字
    public static string NotificationStatus(NotificationStatus value) => value switch
    {
        Enums.NotificationStatus.Pending => "待发送",
        Enums.NotificationStatus.Sent => "已发送",
        Enums.NotificationStatus.Failed => "发送失败",
        _ => "未知",
    };

    // 审计结果文字
    public static string AuditResult(Enums.AuditResult value) => value switch
    {
        Enums.AuditResult.Success => "成功",
        Enums.AuditResult.Failed => "失败",
        Enums.AuditResult.Forbidden => "拒绝访问",
        Enums.AuditResult.InvalidParameter => "参数错误",
        _ => "未知",
    };

    // 备份类型文字
    public static string BackupType(Enums.BackupType value) => value switch
    {
        Enums.BackupType.Full => "全量",
        _ => "未知",
    };
}

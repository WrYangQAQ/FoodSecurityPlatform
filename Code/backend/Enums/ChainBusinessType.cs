namespace FSSystem.Enums;

public enum ChainBusinessType : byte
{
    // 批次创建
    BatchCreated = 1,
    // 环节记录
    StageRecord = 2,
    // 检测报告
    InspectionReport = 3,
    // 报告核验
    ReportVerification = 4,
    // 召回创建
    RecallCreated = 5,
    // 召回完成
    RecallCompleted = 6,
}

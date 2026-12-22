namespace FSSystem.Enums;

public enum ReportVerifyStatus : byte
{
    // 待核验
    Pending = 0,
    // 核验通过
    Approved = 1,
    // 核验驳回
    Rejected = 2,
}

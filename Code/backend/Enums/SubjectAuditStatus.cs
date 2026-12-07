namespace FSSystem.Enums;

public enum SubjectAuditStatus : byte
{
    // 待审核
    Pending = 0,
    // 通过
    Approved = 1,
    // 驳回
    Rejected = 2,
}

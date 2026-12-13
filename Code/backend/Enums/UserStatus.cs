namespace FSSystem.Enums;

public enum UserStatus : byte
{
    // 待审核
    PendingReview = 0,
    // 正常
    Active = 1,
    // 禁用
    Disabled = 2,
    // 锁定
    Locked = 3,
}

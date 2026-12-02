namespace FSSystem.Enums;

public enum BatchParticipantStatus : byte
{
    // 待授权
    Pending = 0,
    // 已授权
    Authorized = 1,
    // 已撤销
    Revoked = 2,
}

using FSSystem.Enums;

namespace FSSystem.Entity;

public class User
{
    // 主键
    public long Id { get; set; }

    // 登录名
    public string Username { get; set; } = null!;

    // Identity PasswordHasher 输出，自带盐和参数
    public string PasswordHash { get; set; } = null!;

    // 真实姓名/联系人
    public string? RealName { get; set; }

    // 0待审核 1正常 2禁用 3锁定
    public UserStatus Status { get; set; }

    // 连续失败次数
    public int FailedLoginCount { get; set; }

    // 锁定截止时间
    public DateTime? LockoutEnd { get; set; }

    // 最后登录时间
    public DateTime? LastLoginAt { get; set; }

    // 全局 token 失效版本号
    public int TokenVersion { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 更新时间
    public DateTime UpdatedAt { get; set; }
}

namespace FSSystem.Entity;

public class RefreshToken
{
    // 主键
    public long Id { get; set; }

    // 所属用户
    public long UserId { get; set; }

    // RT 的 SHA-256 hex，不存明文
    public string TokenHash { get; set; } = null!;

    // 过期时间
    public DateTime ExpiresAt { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 撤销时间
    public DateTime? RevokedAt { get; set; }

    // 轮换后新 RT 的哈希
    public string? ReplacedByTokenHash { get; set; }

    // 安全重试所属的客户端请求标识
    public string? RetryRequestId { get; set; }

    // 安全重试窗口截止时间
    public DateTime? RetryExpiresAt { get; set; }

    // 生成安全重试状态时的用户令牌版本
    public int? RetryTokenVersion { get; set; }

    // 加密保存的后继刷新令牌，仅用于窗口内安全重试
    public string? ReplacementTokenCipher { get; set; }

    // 创建 IP，兼容 IPv6
    public string? CreatedByIp { get; set; }

    // 客户端 UA
    public string? UserAgent { get; set; }
}

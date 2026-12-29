namespace FSSystem.Config;

// JWT 与令牌相关配置，绑定 appsettings 的 Jwt 节点
public class JwtOptions
{
    // 令牌签发者
    public string Issuer { get; set; } = "FSSystem";

    // 令牌接收方
    public string Audience { get; set; } = "FSSystemClient";

    // 对称签名密钥，长度不少于 32 字节
    public string SigningKey { get; set; } = string.Empty;

    // 访问令牌有效期（分钟）
    public int AccessTokenMinutes { get; set; } = 30;

    // 刷新令牌有效期（天）
    public int RefreshTokenDays { get; set; } = 14;
}

// 统计聚合配置，绑定 appsettings 的 Statistics 节点
public class StatisticsOptions
{
    // 统计使用的业务时区，默认按中国标准时间划分自然日
    public string TimeZone { get; set; } = "Asia/Shanghai";
}

// 登录安全策略配置，绑定 appsettings 的 Security 节点
public class SecurityOptions
{
    // 是否强制校验图形验证码
    public bool RequireCaptcha { get; set; } = true;

    // 验证码有效期（秒）
    public int CaptchaSeconds { get; set; } = 300;

    // 允许的连续登录失败次数
    public int MaxLoginFailures { get; set; } = 5;

    // 登录失败达到上限后的锁定分钟数
    public int LockoutMinutes { get; set; } = 15;

    // 认证类接口（验证码、登录、刷新、注册）每分钟每 IP 的请求上限
    public int AuthRateLimitPerMinute { get; set; } = 20;

    // 同一刷新令牌的安全重试窗口（秒），0 表示关闭；需覆盖前端锁租约与网络延迟
    public int RefreshRetrySeconds { get; set; } = 120;

    // 过期重试状态清理周期（秒）
    public int RefreshRetryCleanupSeconds { get; set; } = 3600;

    // Data Protection 密钥环目录，相对路径按内容根目录解析
    public string DataProtectionKeyPath { get; set; } = "App_Data/keys";

    // 二维码内容中使用的站点根地址
    public string PublicBaseUrl { get; set; } = "http://localhost:5052";

    // 允许跨域访问的前端来源，支持多个
    public string[] AllowedOrigins { get; set; } = Array.Empty<string>();

    // 可信反向代理地址，只有来自这些地址的 X-Forwarded-For 才会被采信
    public string[] TrustedProxies { get; set; } = Array.Empty<string>();
}

// 上传文件存储配置，绑定 appsettings 的 FileStorage 节点
public class FileStorageOptions
{
    // 文件保存根目录，相对路径以程序内容根目录为基准
    public string RootPath { get; set; } = "App_Data/uploads";

    // 单张图片允许的最大字节数
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;

    // 单个文档允许的最大字节数
    public long MaxDocumentBytes { get; set; } = 10 * 1024 * 1024;

    // 图片扩展名白名单
    public string[] ImageExtensions { get; set; } = [".jpg", ".jpeg", ".png", ".webp"];

    // 文档扩展名白名单
    public string[] DocumentExtensions { get; set; } = [".pdf"];

    // 单个环节记录允许的附件数量上限
    public int MaxAttachmentsPerStage { get; set; } = 5;
}

// 备份功能配置，绑定 appsettings 的 Backup 节点
public class BackupOptions
{
    // 备份文件保存目录
    public string Directory { get; set; } = "App_Data/backups";
}

// 初始化种子数据配置，绑定 appsettings 的 Seed 节点
public class SeedOptions
{
    // 是否在启动时写入演示账号与基础数据，生产环境必须保持关闭
    public bool Enabled { get; set; }

    // 管理员初始密码，只能通过用户机密或环境变量提供
    public string AdminPassword { get; set; } = string.Empty;

    // 演示账号统一初始密码，只能通过用户机密或环境变量提供
    public string DemoPassword { get; set; } = string.Empty;

    // 是否把已存在演示账号的密码重置为当前配置值，用于凭据轮换
    public bool ResetExistingPasswords { get; set; }
}

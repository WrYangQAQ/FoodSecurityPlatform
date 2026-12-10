using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 登录请求，验证码为必填项以抵御脚本爆破
public class LoginRequest
{
    // 登录名
    [Required(ErrorMessage = "请输入用户名")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "用户名长度需在 3~50 个字符之间")]
    public string UserName { get; set; } = string.Empty;

    // 登录密码
    [Required(ErrorMessage = "请输入密码")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "密码长度需在 8~128 个字符之间")]
    public string Password { get; set; } = string.Empty;

    // 验证码标识
    [Required(ErrorMessage = "请先获取验证码")]
    [StringLength(64)]
    public string CaptchaId { get; set; } = string.Empty;

    // 用户输入的验证码
    [Required(ErrorMessage = "请输入验证码")]
    [StringLength(16)]
    public string CaptchaCode { get; set; } = string.Empty;
}

// 刷新令牌请求
public class RefreshRequest
{
    // 上一次登录或刷新得到的刷新令牌
    [Required(ErrorMessage = "缺少刷新令牌")]
    [StringLength(512)]
    public string RefreshToken { get; set; } = string.Empty;

    // 客户端为一次刷新尝试生成的不可预测标识，用于区分安全重试与独立重用
    [StringLength(128, MinimumLength = 16, ErrorMessage = "刷新请求标识长度不合法")]
    public string? RequestId { get; set; }
}

// 退出登录请求
public class LogoutRequest
{
    // 需要撤销的刷新令牌，为空时撤销当前用户全部令牌
    [StringLength(512)]
    public string? RefreshToken { get; set; }
}

// 修改密码请求
public class ChangePasswordRequest
{
    // 当前密码
    [Required(ErrorMessage = "请输入当前密码")]
    [StringLength(128, MinimumLength = 8)]
    public string CurrentPassword { get; set; } = string.Empty;

    // 新密码
    [Required(ErrorMessage = "请输入新密码")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "新密码长度需在 8~128 个字符之间")]
    public string NewPassword { get; set; } = string.Empty;

    // 确认新密码
    [Required(ErrorMessage = "请再次输入新密码")]
    [Compare(nameof(NewPassword), ErrorMessage = "两次输入的新密码不一致")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

// 验证码响应
public class CaptchaResponse
{
    // 验证码标识，登录时需要回传
    public string CaptchaId { get; set; } = string.Empty;

    // SVG 图片的 DataUrl，可直接放入 img 标签
    public string Image { get; set; } = string.Empty;

    // 有效期秒数
    public int ExpiresIn { get; set; }
}

// 令牌与用户信息响应
public class TokenResultDto
{
    // 访问令牌
    public string AccessToken { get; set; } = string.Empty;

    // 访问令牌过期时间（UTC）
    public DateTime AccessTokenExpiresAt { get; set; }

    // 刷新令牌
    public string RefreshToken { get; set; } = string.Empty;

    // 刷新令牌过期时间（UTC）
    public DateTime RefreshTokenExpiresAt { get; set; }

    // 当前用户信息
    public UserProfileDto User { get; set; } = new();
}

// 当前登录用户信息
public class UserProfileDto
{
    // 用户 Id
    public long Id { get; set; }

    // 登录名
    public string Username { get; set; } = string.Empty;

    // 真实姓名
    public string? RealName { get; set; }

    // 账号状态值
    public UserStatus Status { get; set; }

    // 账号状态文字
    public string StatusText { get; set; } = string.Empty;

    // 角色编码集合
    public string[] Roles { get; set; } = Array.Empty<string>();

    // 关联主体信息，消费者为空
    public SubjectBriefDto? Subject { get; set; }
}

// 主体简要信息
public class SubjectBriefDto
{
    // 主体 Id
    public long Id { get; set; }

    // 主体名称
    public string Name { get; set; } = string.Empty;

    // 主体类型值
    public SubjectType SubjectType { get; set; }

    // 主体类型文字
    public string SubjectTypeText { get; set; } = string.Empty;

    // 资质审核状态值
    public SubjectAuditStatus AuditStatus { get; set; }

    // 资质审核状态文字
    public string AuditStatusText { get; set; } = string.Empty;
}

// 农户、企业、检测机构的注册请求，注册后进入待审核状态
public class RegisterSubjectRequest : RegisterRequest
{
    // 主体类型，只允许农户、生产企业、检测机构
    [Required(ErrorMessage = "请选择主体类型")]
    public SubjectType SubjectType { get; set; }

    // 主体名称
    [Required(ErrorMessage = "请输入主体名称")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "主体名称长度需在 2~100 个字符之间")]
    public string SubjectName { get; set; } = string.Empty;

    // 营业执照或资质编号
    [StringLength(50)]
    public string? LicenseNo { get; set; }

    // 主体地址
    [StringLength(255)]
    public string? Address { get; set; }

    // 联系电话
    [StringLength(20)]
    public string? ContactPhone { get; set; }
}

// 管理员重置密码后的返回结果
public class ResetPasswordResultDto
{
    // 用户 Id
    public long UserId { get; set; }

    // 仅本次返回的一次性新密码
    public string NewPassword { get; set; } = string.Empty;
}

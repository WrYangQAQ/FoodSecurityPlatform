using System.ComponentModel.DataAnnotations;

namespace FSSystem.DTO
{
    // 消费者注册请求，主体类账号使用 RegisterSubjectRequest 扩展
    public class RegisterRequest
    {
        // 登录名，只允许字母、数字与下划线
        [Required(ErrorMessage = "请输入用户名")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "用户名长度需在 3~50 个字符之间")]
        public string UserName { get; set; } = string.Empty;

        // 登录密码
        [Required(ErrorMessage = "请输入密码")]
        [StringLength(128, MinimumLength = 8, ErrorMessage = "密码长度需在 8~128 个字符之间")]
        public string Password { get; set; } = string.Empty;

        // 确认密码，必须与密码一致
        [Required(ErrorMessage = "请再次输入密码")]
        [Compare(nameof(Password), ErrorMessage = "两次输入的密码不一致")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // 真实姓名或联系人
        [StringLength(50, ErrorMessage = "姓名不能超过 50 个字符")]
        public string? RealName { get; set; }
    }
}

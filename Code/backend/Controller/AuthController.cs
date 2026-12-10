using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FSSystem.Controller;

// 认证接口：验证码、注册、登录、刷新、退出与改密
[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService) : BaseController
{
    // 获取图形验证码
    [HttpGet("captcha")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public IActionResult Captcha()
    {
        return ReturnResponse(SuccessResponse(authService.GetCaptcha(), "验证码获取成功"));
    }

    // 注册消费者账号
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        var userId = await authService.RegisterConsumerAsync(request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { userId }, "注册成功，请登录"));
    }

    // 注册农户、企业或检测机构账号，注册后等待监管审核
    [HttpPost("register-subject")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> RegisterSubject([FromBody] RegisterSubjectRequest request, CancellationToken cancellationToken)
    {
        var userId = await authService.RegisterSubjectAsync(request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { userId }, "注册成功，可登录后上传资质材料，等待监管人员审核"));
    }

    // 账号登录
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return ReturnResponse(SuccessResponse(result, "登录成功"));
    }

    // 刷新访问令牌
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(request.RefreshToken, request.RequestId, cancellationToken);
        return ReturnResponse(SuccessResponse(result, "刷新成功"));
    }

    // 退出登录
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request, CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(RequireUserId(), request?.RefreshToken, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "已退出登录"));
    }

    // 修改密码
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await authService.ChangePasswordAsync(RequireUserId(), request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "密码修改成功，请重新登录"));
    }

    // 查询当前登录用户资料
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var profile = await authService.GetProfileAsync(RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(profile));
    }
}

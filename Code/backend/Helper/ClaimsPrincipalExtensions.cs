using System.Security.Claims;

namespace FSSystem.Helper;

// 当前登录用户信息读取扩展，令牌中的声明统一在这里解析
public static class ClaimsPrincipalExtensions
{
    // 读取令牌主体中的用户 Id，缺失或格式错误时返回空
    public static long? GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue("sub");
        return long.TryParse(value, out var id) ? id : null;
    }

    // 读取令牌中的登录名
    public static string? GetUsername(this ClaimsPrincipal principal)
    {
        return principal.FindFirstValue("name");
    }

    // 读取令牌中的令牌版本号，用于比对用户全局失效版本
    public static int GetTokenVersion(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue("tokenVersion");
        return int.TryParse(value, out var version) ? version : 0;
    }

    // 读取令牌携带的全部角色编码
    public static string[] GetRoleCodes(this ClaimsPrincipal principal)
    {
        return principal.FindAll("role").Select(claim => claim.Value).ToArray();
    }
}

namespace FSSystem.Helper;

// HTTP 请求信息读取扩展，统一审计日志与查询记录中的客户端标识
public static class HttpContextExtensions
{
    // 读取客户端 IP，仅使用转发中间件按可信代理配置改写后的连接地址
    public static string? GetClientIp(this HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null)
        {
            return null;
        }

        // 本机访问可能走 IPv6 环回，统一显示为 IPv4 环回便于审计阅读
        if (System.Net.IPAddress.IsLoopback(address))
        {
            return "127.0.0.1";
        }

        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }

    // 读取客户端 UA，并限制长度避免超长字段写入失败
    public static string? GetClientUserAgent(this HttpContext context)
    {
        var userAgent = context.Request.Headers.UserAgent.ToString();
        return string.IsNullOrWhiteSpace(userAgent) ? null : MaskHelper.Text(userAgent, 255);
    }
}

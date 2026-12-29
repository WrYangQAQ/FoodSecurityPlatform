namespace FSSystem.Config;

// 安全响应头中间件：统一加上防止 MIME 嗅探、点击劫持与内容注入的头部
public class SecurityHeadersMiddleware
{
    // 请求管道中的下一个中间件
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    // 在响应开始前写入安全头，API 响应禁止缓存
    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            // 禁止浏览器猜测响应类型，降低 XSS 与内容嗅探风险
            headers["X-Content-Type-Options"] = "nosniff";

            // 禁止页面被第三方站点嵌入，防范点击劫持
            headers["X-Frame-Options"] = "DENY";

            // 不向后端以外的地址发送来源信息
            headers["Referrer-Policy"] = "no-referrer";

            // 关闭不需要的浏览器特性
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

            // 接口响应一律不缓存，避免敏感数据残留在浏览器
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                headers["Cache-Control"] = "no-store, no-cache, must-revalidate";
                headers["Pragma"] = "no-cache";
            }

            // 后端只返回 JSON 与文件下载，使用最严格的 CSP
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";

            return Task.CompletedTask;
        });

        await _next(context);
    }
}

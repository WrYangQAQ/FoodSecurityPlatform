using System.Text.Json;
using FSSystem.Exceptions;

namespace FSSystem.Config;

// 全局异常中间件：把业务异常与未处理异常转换成统一 JSON 响应，避免泄露堆栈
public class ExceptionHandlingMiddleware
{
    // 请求管道中的下一个中间件
    private readonly RequestDelegate _next;

    // 日志记录器
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    // 捕获后续管道抛出的异常并按类型输出响应
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (BusinessException ex)
        {
            // 业务异常属于可预期结果，记录为警告即可
            _logger.LogWarning("业务异常 {Path} -> {Code}: {Message}", context.Request.Path, ex.Code, ex.Message);
            await WriteAsync(context, ex.Message, ex.Code);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning("未授权访问 {Path}: {Message}", context.Request.Path, ex.Message);
            await WriteAsync(context, string.IsNullOrWhiteSpace(ex.Message) ? "未登录或登录状态已失效" : ex.Message, FSSystem.Enum.ResponseCode.Unauthorized);
        }
        catch (KeyNotFoundException ex)
        {
            await WriteAsync(context, string.IsNullOrWhiteSpace(ex.Message) ? "请求的资源不存在" : ex.Message, FSSystem.Enum.ResponseCode.NotFound);
        }
        catch (JsonException)
        {
            await WriteAsync(context, "请求数据格式不正确", FSSystem.Enum.ResponseCode.InvalidInput);
        }
        catch (Exception ex)
        {
            // 未处理异常只记录详细堆栈，响应中不暴露内部信息
            _logger.LogError(ex, "未处理异常 {Path}", context.Request.Path);
            await WriteAsync(context, "系统繁忙，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }
    }

    // 如果响应尚未开始，则写入统一失败响应
    private static async Task WriteAsync(HttpContext context, string message, FSSystem.Enum.ResponseCode code)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = ApiResultMapper.ToHttpStatusCode(code);
        context.Response.ContentType = "application/json; charset=utf-8";
        var response = new DTO.ApiResponse(false, message, null, code);
        await context.Response.WriteAsJsonAsync(response);
    }
}

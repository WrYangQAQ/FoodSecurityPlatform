using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FSSystem.Service;

// 审计日志服务：使用独立作用域写入，避免业务事务回滚时丢失安全记录
public class AuditService
{
    // 用于创建独立作用域的工厂
    private readonly IServiceScopeFactory _scopeFactory;

    // 当前请求上下文，用于读取 IP 与 UA
    private readonly IHttpContextAccessor _httpContextAccessor;

    // 日志记录器
    private readonly ILogger<AuditService> _logger;

    public AuditService(IServiceScopeFactory scopeFactory, IHttpContextAccessor httpContextAccessor, ILogger<AuditService> logger)
    {
        _scopeFactory = scopeFactory;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    // 写入一条审计日志，详情自动脱敏并截断
    public async Task WriteAsync(long? userId, string? username, string action, string module, AuditResult result,
        string? targetType = null, string? targetId = null, string? detail = null, string? errorCode = null)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<AuditRepository>();
            var context = _httpContextAccessor.HttpContext;

            var log = new AuditLog
            {
                UserId = userId,
                Username = string.IsNullOrWhiteSpace(username) ? null : MaskHelper.Text(username, 50),
                Action = action,
                Module = module,
                TargetType = targetType,
                TargetId = targetId,
                Result = result,
                ErrorCode = errorCode,
                Detail = MaskHelper.Text(detail, 1000),
                Ip = context?.GetClientIp(),
                UserAgent = context?.GetClientUserAgent(),
                CreatedAt = DateTime.UtcNow,
            };

            // 显式使用无取消令牌，避免请求中断导致审计记录丢失
            await repository.AddAsync(log, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // 审计写入失败不能影响主业务，只记录服务端日志
            _logger.LogWarning(ex, "审计日志写入失败 {Action} {Module}", action, module);
        }
    }

    // 记录操作成功
    public Task SuccessAsync(long? userId, string? username, string action, string module,
        string? targetType = null, string? targetId = null, string? detail = null)
    {
        return WriteAsync(userId, username, action, module, AuditResult.Success, targetType, targetId, detail);
    }

    // 记录操作失败
    public Task FailAsync(long? userId, string? username, string action, string module,
        string? targetType = null, string? targetId = null, string? detail = null, string? errorCode = null)
    {
        return WriteAsync(userId, username, action, module, AuditResult.Failed, targetType, targetId, detail, errorCode);
    }

    // 记录越权访问
    public Task ForbiddenAsync(long? userId, string? username, string action, string module,
        string? targetType = null, string? targetId = null, string? detail = null)
    {
        return WriteAsync(userId, username, action, module, AuditResult.Forbidden, targetType, targetId, detail);
    }

    // 记录参数错误
    public Task InvalidAsync(long? userId, string? username, string action, string module,
        string? targetType = null, string? targetId = null, string? detail = null)
    {
        return WriteAsync(userId, username, action, module, AuditResult.InvalidParameter, targetType, targetId, detail);
    }
}

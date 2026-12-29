using FSSystem.Config;
using FSSystem.Repository;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 定期清理已过安全重试窗口的加密令牌与请求标识，避免过期敏感状态长期留存
public class RefreshRetryCleanupService : BackgroundService
{
    // 请求作用域工厂，后台任务不能直接复用请求作用域仓储
    private readonly IServiceScopeFactory _scopeFactory;

    // 安全策略配置
    private readonly SecurityOptions _options;

    // 日志
    private readonly ILogger<RefreshRetryCleanupService> _logger;

    public RefreshRetryCleanupService(IServiceScopeFactory scopeFactory, IOptions<SecurityOptions> options,
        ILogger<RefreshRetryCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    // 启动后立即清理一次，之后按配置周期执行
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.RefreshRetryCleanupSeconds));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var userRepository = scope.ServiceProvider.GetRequiredService<UserRepository>();
                var affected = await userRepository.ClearExpiredRefreshRetryStateAsync(DateTime.UtcNow, stoppingToken);
                if (affected > 0)
                {
                    _logger.LogInformation("已清理 {Count} 条过期刷新令牌重试状态", affected);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "清理过期刷新令牌重试状态失败");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

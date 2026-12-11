using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 统计服务：为管理端提供总览、趋势、分类分布与主体活跃度
public class StatisticsService
{
    // 统计查询仓储
    private readonly StatisticsRepository _statisticsRepository;

    // 统计使用的业务时区
    private readonly TimeZoneInfo _timeZone;

    public StatisticsService(StatisticsRepository statisticsRepository, IOptions<StatisticsOptions> options)
    {
        _statisticsRepository = statisticsRepository;
        _timeZone = BusinessTime.Resolve(options.Value.TimeZone);
    }

    // 查询管理端总览指标
    public Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        return _statisticsRepository.GetDashboardAsync(cancellationToken);
    }

    // 查询最近若干天的扫码查询趋势
    public Task<List<TrendPointDto>> GetQueryTrendAsync(int days, CancellationToken cancellationToken = default)
    {
        var safeDays = Math.Clamp(days, 1, 90);
        return _statisticsRepository.QueryTrendAsync(BusinessTime.DayStartUtc(_timeZone, safeDays - 1), cancellationToken);
    }

    // 查询最近若干天的批次登记趋势
    public Task<List<TrendPointDto>> GetBatchTrendAsync(int days, CancellationToken cancellationToken = default)
    {
        var safeDays = Math.Clamp(days, 1, 90);
        return _statisticsRepository.BatchTrendAsync(BusinessTime.DayStartUtc(_timeZone, safeDays - 1), cancellationToken);
    }

    // 查询产品分类的批次分布
    public Task<List<CategoryDistributionDto>> GetCategoryDistributionAsync(CancellationToken cancellationToken = default)
    {
        return _statisticsRepository.CategoryDistributionAsync(cancellationToken);
    }

    // 查询主体活跃度排行，补齐主体类型文字
    public async Task<List<SubjectActivityDto>> GetSubjectActivityAsync(int top, CancellationToken cancellationToken = default)
    {
        var items = await _statisticsRepository.SubjectActivityAsync(Math.Clamp(top, 1, 50), cancellationToken);
        foreach (var item in items)
        {
            item.SubjectTypeText = EnumText.SubjectType(item.SubjectType);
        }

        return items;
    }
}

using FSSystem.Config;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 统计接口：管理端总览、趋势、分类分布与主体活跃度
[ApiController]
[Route("api/statistics")]
[Authorize(Roles = "REGULATOR,ADMIN")]
public class StatisticsController(StatisticsService statisticsService) : BaseController
{
    // 管理端总览指标
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken cancellationToken)
    {
        var dashboard = await statisticsService.GetDashboardAsync(cancellationToken);
        return ReturnResponse(SuccessResponse(dashboard));
    }

    // 扫码查询趋势
    [HttpGet("query-trend")]
    public async Task<IActionResult> QueryTrend([FromQuery] int days, CancellationToken cancellationToken)
    {
        var points = await statisticsService.GetQueryTrendAsync(days, cancellationToken);
        return ReturnResponse(SuccessResponse(points));
    }

    // 批次登记趋势
    [HttpGet("batch-trend")]
    public async Task<IActionResult> BatchTrend([FromQuery] int days, CancellationToken cancellationToken)
    {
        var points = await statisticsService.GetBatchTrendAsync(days, cancellationToken);
        return ReturnResponse(SuccessResponse(points));
    }

    // 分类批次分布
    [HttpGet("categories")]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken)
    {
        var items = await statisticsService.GetCategoryDistributionAsync(cancellationToken);
        return ReturnResponse(SuccessResponse(items));
    }

    // 主体活跃度排行
    [HttpGet("subjects")]
    public async Task<IActionResult> Subjects([FromQuery] int top, CancellationToken cancellationToken)
    {
        var items = await statisticsService.GetSubjectActivityAsync(top, cancellationToken);
        return ReturnResponse(SuccessResponse(items));
    }
}

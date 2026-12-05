using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Helper;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 溯源码接口：消费者公开查询与主体生成管理
[ApiController]
[Route("api/trace")]
public class TraceController(TraceService traceService) : BaseController
{
    // 消费者扫码查询全流程信息
    [HttpGet("{code}")]
    [AllowAnonymous]
    public async Task<IActionResult> Query(string code, CancellationToken cancellationToken)
    {
        var view = await traceService.QueryAsync(code, HttpContext.GetClientIp(), HttpContext.GetClientUserAgent(), cancellationToken);
        return ReturnResponse(SuccessResponse(view, view.VerifyMessage));
    }

    // 仅校验溯源码与哈希链真伪
    [HttpGet("{code}/verify")]
    [AllowAnonymous]
    public async Task<IActionResult> Verify(string code, CancellationToken cancellationToken)
    {
        var report = await traceService.VerifyAsync(code, cancellationToken);
        return ReturnResponse(SuccessResponse(report, BuildVerifyMessage(report.ChainValid, report.BusinessValid)));
    }

    // 批量为批次生成溯源码
    [HttpPost("batch/{batchId:long}/codes")]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> Generate(long batchId, [FromBody] TraceCodeGenerateRequest request, CancellationToken cancellationToken)
    {
        var codes = await traceService.GenerateAsync(batchId, request.Count, RequireUserId(), CurrentUsername, IsAdmin, cancellationToken);
        return ReturnResponse(SuccessResponse(codes, $"已生成 {codes.Count} 个溯源码"));
    }

    // 查询批次下的溯源码
    [HttpGet("batch/{batchId:long}/codes")]
    [Authorize]
    public async Task<IActionResult> ListCodes(long batchId, CancellationToken cancellationToken)
    {
        var codes = await traceService.ListCodesAsync(batchId, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(codes));
    }

    // 查询扫码记录
    [HttpGet("records")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Records([FromQuery] QueryRecordQuery query, CancellationToken cancellationToken)
    {
        var result = await traceService.ListQueryRecordsAsync(query, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }
}

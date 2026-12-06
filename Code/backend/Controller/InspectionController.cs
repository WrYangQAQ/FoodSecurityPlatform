using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 检测报告接口：机构上传、监管核验与报告查询下载
[ApiController]
[Route("api/inspections")]
[Authorize]
public class InspectionController(InspectionService inspectionService) : BaseController
{
    // 上传检测报告
    [HttpPost]
    [Authorize(Roles = "INSPECTOR")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Submit([FromForm] InspectionSubmitRequest request, IFormFile? file, CancellationToken cancellationToken)
    {
        var id = await inspectionService.SubmitAsync(RequireUserId(), CurrentUsername, request, file, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "检测报告已提交并写入存证"));
    }

    // 分页查询检测报告
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] InspectionQuery query, CancellationToken cancellationToken)
    {
        var result = await inspectionService.ListAsync(query, IsStaff, RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询检测报告详情
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var report = await inspectionService.GetAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(report));
    }

    // 下载检测报告文件
    [HttpGet("{id:long}/file")]
    public async Task<IActionResult> Download(long id, CancellationToken cancellationToken)
    {
        var (stream, fileName, contentType) = await inspectionService.DownloadAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return File(stream, contentType, fileName);
    }

    // 监管人员核验检测报告
    [HttpPut("{id:long}/verify")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Verify(long id, [FromBody] InspectionVerifyRequest request, CancellationToken cancellationToken)
    {
        await inspectionService.VerifyAsync(id, RequireUserId(), CurrentUsername, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, request.Approved == true ? "报告核验通过" : "报告已驳回"));
    }
}

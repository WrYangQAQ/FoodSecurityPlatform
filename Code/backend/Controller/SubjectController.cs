using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 主体档案接口：资料维护、资质上传与监管审核
[ApiController]
[Route("api/subjects")]
[Authorize]
public class SubjectController(SubjectService subjectService) : BaseController
{
    // 查询当前账号的主体档案
    [HttpGet("mine")]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        var subject = await subjectService.GetMineAsync(RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(subject));
    }

    // 修改当前账号的主体资料
    [HttpPut("mine")]
    [Authorize(Roles = "FARMER,ENTERPRISE,INSPECTOR")]
    public async Task<IActionResult> UpdateMine([FromBody] SubjectUpdateRequest request, CancellationToken cancellationToken)
    {
        await subjectService.UpdateMineAsync(RequireUserId(), request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "资料已保存，变更内容需要重新审核"));
    }

    // 上传主体资质附件
    [HttpPost("mine/qualifications")]
    [Authorize(Roles = "FARMER,ENTERPRISE,INSPECTOR")]
    public async Task<IActionResult> UploadQualifications([FromForm] List<IFormFile> files, CancellationToken cancellationToken)
    {
        var collection = new FormFileCollection();
        collection.AddRange(files);
        var result = await subjectService.UploadQualificationsAsync(RequireUserId(), collection, cancellationToken);
        return ReturnResponse(SuccessResponse(result, "资质上传成功"));
    }

    // 删除主体资质附件
    [HttpDelete("qualifications/{id:long}")]
    [Authorize(Roles = "FARMER,ENTERPRISE,INSPECTOR")]
    public async Task<IActionResult> DeleteQualification(long id, CancellationToken cancellationToken)
    {
        await subjectService.DeleteQualificationAsync(RequireUserId(), id, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "资质附件已删除"));
    }

    // 下载主体资质附件
    [HttpGet("qualifications/{id:long}/file")]
    public async Task<IActionResult> DownloadQualification(long id, CancellationToken cancellationToken)
    {
        var (stream, fileName, contentType) = await subjectService.DownloadQualificationAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return File(stream, contentType, fileName);
    }

    // 分页查询主体列表
    [HttpGet]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> List([FromQuery] SubjectQuery query, CancellationToken cancellationToken)
    {
        var result = await subjectService.ListAsync(query, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询指定主体档案
    [HttpGet("{id:long}")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var subject = await subjectService.GetByIdAsync(id, cancellationToken);
        return ReturnResponse(SuccessResponse(subject));
    }

    // 审核主体资质
    [HttpPut("{id:long}/audit")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Audit(long id, [FromBody] SubjectAuditRequest request, CancellationToken cancellationToken)
    {
        await subjectService.AuditAsync(RequireUserId(), CurrentUsername, id, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, request.Approved == true ? "主体审核通过" : "主体审核已驳回"));
    }
}

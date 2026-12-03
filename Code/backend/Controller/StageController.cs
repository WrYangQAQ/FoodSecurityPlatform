using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 环节记录接口：草稿录入、附件上传、提交存证与详情查询
[ApiController]
[Route("api/stages")]
[Authorize]
public class StageController(StageRecordService stageRecordService) : BaseController
{
    // 新增环节记录，可立即提交存证
    [HttpPost]
    [Authorize(Roles = "FARMER,ENTERPRISE")]
    public async Task<IActionResult> Create([FromBody] StageRecordCreateRequest request, CancellationToken cancellationToken)
    {
        var id = await stageRecordService.CreateAsync(RequireUserId(), CurrentUsername, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, request.Submit ? "环节已录入并写入存证" : "环节草稿已保存"));
    }

    // 修改环节草稿
    [HttpPut("{id:long}")]
    [Authorize(Roles = "FARMER,ENTERPRISE")]
    public async Task<IActionResult> Update(long id, [FromBody] StageRecordUpdateRequest request, CancellationToken cancellationToken)
    {
        await stageRecordService.UpdateDraftAsync(id, RequireUserId(), CurrentUsername, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "草稿已保存"));
    }

    // 上传环节附件
    [HttpPost("{id:long}/attachments")]
    [Authorize(Roles = "FARMER,ENTERPRISE")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> UploadAttachment(long id, IFormFile? file, CancellationToken cancellationToken)
    {
        var attachment = await stageRecordService.AddAttachmentAsync(id, RequireUserId(), CurrentUsername, file, cancellationToken);
        return ReturnResponse(SuccessResponse(attachment, "附件上传成功"));
    }

    // 删除环节附件
    [HttpDelete("{id:long}/attachments/{attachmentId:long}")]
    [Authorize(Roles = "FARMER,ENTERPRISE")]
    public async Task<IActionResult> DeleteAttachment(long id, long attachmentId, CancellationToken cancellationToken)
    {
        await stageRecordService.DeleteAttachmentAsync(id, attachmentId, RequireUserId(), CurrentUsername, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "附件已删除"));
    }

    // 下载环节附件
    [HttpGet("{id:long}/attachments/{attachmentId:long}/file")]
    public async Task<IActionResult> DownloadAttachment(long id, long attachmentId, CancellationToken cancellationToken)
    {
        var (stream, fileName, contentType) = await stageRecordService.DownloadAttachmentAsync(id, attachmentId, RequireUserId(), IsStaff, cancellationToken);
        return File(stream, contentType, fileName);
    }

    // 提交环节草稿并写入哈希链
    [HttpPost("{id:long}/submit")]
    [Authorize(Roles = "FARMER,ENTERPRISE")]
    public async Task<IActionResult> Submit(long id, CancellationToken cancellationToken)
    {
        await stageRecordService.SubmitAsync(id, RequireUserId(), CurrentUsername, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "环节存证成功"));
    }

    // 查询环节记录详情
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var record = await stageRecordService.GetAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(record));
    }
}

using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 批次接口：批次登记、列表详情与参与主体授权
[ApiController]
[Route("api/batches")]
[Authorize]
public class BatchController(BatchService batchService, StageRecordService stageRecordService) : BaseController
{
    // 登记新批次
    [HttpPost]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> Create([FromBody] BatchCreateRequest request, CancellationToken cancellationToken)
    {
        var id = await batchService.CreateAsync(RequireUserId(), CurrentUsername, IsAdmin, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "批次登记成功，已写入存证"));
    }

    // 分页查询批次
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] BatchQuery query, CancellationToken cancellationToken)
    {
        var result = await batchService.ListAsync(query, IsStaff, RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询批次详情
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var detail = await batchService.GetAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(detail));
    }

    // 查询批次参与主体
    [HttpGet("{id:long}/participants")]
    public async Task<IActionResult> Participants(long id, CancellationToken cancellationToken)
    {
        var participants = await batchService.ListParticipantsAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(participants));
    }

    // 新增批次参与主体授权
    [HttpPost("{id:long}/participants")]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> AddParticipant(long id, [FromBody] ParticipantAddRequest request, CancellationToken cancellationToken)
    {
        var participantId = await batchService.AddParticipantAsync(id, RequireUserId(), CurrentUsername, IsAdmin, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { participantId }, "授权成功"));
    }

    // 撤销批次参与主体授权
    [HttpDelete("{id:long}/participants/{participantId:long}")]
    [Authorize(Roles = "FARMER,ENTERPRISE,ADMIN")]
    public async Task<IActionResult> RevokeParticipant(long id, long participantId, CancellationToken cancellationToken)
    {
        await batchService.RevokeParticipantAsync(id, participantId, RequireUserId(), CurrentUsername, IsAdmin, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "授权已撤销"));
    }

    // 查询批次环节时间线
    [HttpGet("{id:long}/stages")]
    public async Task<IActionResult> Stages(long id, CancellationToken cancellationToken)
    {
        var stages = await stageRecordService.ListByBatchAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(stages));
    }
}

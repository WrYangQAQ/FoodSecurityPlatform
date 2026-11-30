using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 召回接口：召回发起与完成、召回查询与站内通知
[ApiController]
[Route("api/recalls")]
[Authorize]
public class RecallController(RecallService recallService) : BaseController
{
    // 发起召回
    [HttpPost]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Create([FromBody] RecallCreateRequest request, CancellationToken cancellationToken)
    {
        var id = await recallService.CreateAsync(RequireUserId(), CurrentUsername, request, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "召回已发起并写入存证"));
    }

    // 完成召回
    [HttpPut("{id:long}/complete")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> Complete(long id, CancellationToken cancellationToken)
    {
        await recallService.CompleteAsync(id, RequireUserId(), CurrentUsername, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "召回已完成并写入存证"));
    }

    // 分页查询召回单
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] RecallQuery query, CancellationToken cancellationToken)
    {
        var result = await recallService.ListAsync(query, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询召回单详情
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken)
    {
        var recall = await recallService.GetAsync(id, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(recall));
    }

    // 查询我的站内召回通知
    [HttpGet("notifications/mine")]
    public async Task<IActionResult> MyNotifications(CancellationToken cancellationToken)
    {
        var notifications = await recallService.ListMyNotificationsAsync(RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(notifications));
    }

    // 标记召回通知为已读
    [HttpPut("notifications/{id:long}/read")]
    public async Task<IActionResult> Read(long id, CancellationToken cancellationToken)
    {
        await recallService.MarkNotificationReadAsync(id, RequireUserId(), cancellationToken);
        return ReturnResponse(SuccessResponse(null, "通知已标记为已读"));
    }
}

using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 系统管理接口：账号管理、审计日志、数据备份与运行信息
[ApiController]
[Route("api/system")]
[Authorize]
public class SystemController(SystemService systemService, BackupService backupService) : BaseController
{
    // 分页查询账号列表
    [HttpGet("users")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Users([FromQuery] UserAdminQuery query, CancellationToken cancellationToken)
    {
        var result = await systemService.ListUsersAsync(query, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 调整账号角色
    [HttpPut("users/{id:long}/roles")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> AssignRoles(long id, [FromBody] AssignRolesRequest request, CancellationToken cancellationToken)
    {
        await systemService.AssignRolesAsync(RequireUserId(), CurrentUsername, id, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "角色已更新"));
    }

    // 启用或禁用账号
    [HttpPut("users/{id:long}/status")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> SetStatus(long id, [FromBody] UserStatusRequest request, CancellationToken cancellationToken)
    {
        await systemService.SetStatusAsync(RequireUserId(), CurrentUsername, id, request, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "账号状态已更新"));
    }

    // 重置账号密码
    [HttpPost("users/{id:long}/reset-password")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> ResetPassword(long id, CancellationToken cancellationToken)
    {
        var result = await systemService.ResetPasswordAsync(RequireUserId(), CurrentUsername, id, cancellationToken);
        return ReturnResponse(SuccessResponse(result, "密码已重置，请通知用户尽快修改"));
    }

    // 查询审计日志，监管人员也可以查看
    [HttpGet("audit-logs")]
    [Authorize(Roles = "REGULATOR,ADMIN")]
    public async Task<IActionResult> AuditLogs([FromQuery] AuditLogQuery query, CancellationToken cancellationToken)
    {
        var result = await systemService.ListAuditLogsAsync(query, cancellationToken);
        return ReturnResponse(SuccessResponse(result));
    }

    // 查询备份记录
    [HttpGet("backups")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Backups(CancellationToken cancellationToken)
    {
        var items = await backupService.ListAsync(cancellationToken);
        return ReturnResponse(SuccessResponse(items));
    }

    // 执行全量备份
    [HttpPost("backups")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> CreateBackup(CancellationToken cancellationToken)
    {
        var id = await backupService.CreateAsync(RequireUserId(), CurrentUsername, cancellationToken);
        return ReturnResponse(SuccessResponse(new { id }, "备份完成（含数据库逻辑导出与附件文件）"));
    }

    // 校验备份文件完整性（不执行实际恢复）
    [HttpPost("backups/{id:long}/verify")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> VerifyBackup(long id, CancellationToken cancellationToken)
    {
        await backupService.VerifyAsync(id, RequireUserId(), CurrentUsername, cancellationToken);
        return ReturnResponse(SuccessResponse(null, "备份完整性校验通过（未执行实际恢复）"));
    }

    // 查询系统运行信息
    [HttpGet("info")]
    [Authorize(Roles = "ADMIN")]
    public async Task<IActionResult> Info(CancellationToken cancellationToken)
    {
        var info = await systemService.GetSystemInfoAsync(cancellationToken);
        return ReturnResponse(SuccessResponse(info));
    }
}

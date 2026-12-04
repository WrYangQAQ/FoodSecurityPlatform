using FSSystem.Config;
using FSSystem.Entity;
using FSSystem.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FSSystem.Controller;

// 哈希链接口：查询存证、校验链完整性与按存证编号追溯
[ApiController]
[Route("api/chain")]
[Authorize]
public class ChainController(HashChainService hashChainService, BatchService batchService) : BaseController
{
    // 查询批次全部存证
    [HttpGet("batch/{batchId:long}")]
    public async Task<IActionResult> ListByBatch(long batchId, CancellationToken cancellationToken)
    {
        var batch = await batchService.GetAsync(batchId, RequireUserId(), IsStaff, cancellationToken);
        var records = await hashChainService.ListRecordsAsync(batch.Batch.Id, cancellationToken);
        return ReturnResponse(SuccessResponse(records));
    }

    // 校验批次哈希链，可选择同时校验附件文件内容
    [HttpGet("batch/{batchId:long}/verify")]
    public async Task<IActionResult> Verify(long batchId, [FromQuery] bool verifyFiles, CancellationToken cancellationToken)
    {
        await batchService.GetAsync(batchId, RequireUserId(), IsStaff, cancellationToken);
        var report = await hashChainService.VerifyAsync(batchId, verifyFiles, cancellationToken);
        return ReturnResponse(SuccessResponse(report, BuildVerifyMessage(report.ChainValid, report.BusinessValid)));
    }

    // 按存证编号查询存证详情
    [HttpGet("evidence/{evidenceNo}")]
    public async Task<IActionResult> Evidence(string evidenceNo, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(evidenceNo) || evidenceNo.Length > 64)
        {
            return ReturnResponse(FailureResponse("存证编号格式不正确"));
        }

        var record = await hashChainService.FindByEvidenceNoAsync(evidenceNo.Trim(), cancellationToken);
        if (record == null)
        {
            return ReturnResponse(FailureResponse("存证记录不存在", FSSystem.Enum.ResponseCode.NotFound));
        }

        await batchService.GetAsync(record.BatchId, RequireUserId(), IsStaff, cancellationToken);
        return ReturnResponse(SuccessResponse(record));
    }
}

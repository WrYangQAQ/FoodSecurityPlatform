using System.Text.Json;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 溯源码服务：一物一码生成、公开扫码查询、真伪校验与查询记录
public class TraceService
{
    // 溯源码仓储
    private readonly TraceCodeRepository _traceCodeRepository;

    // 批次仓储
    private readonly BatchRepository _batchRepository;

    // 产品仓储
    private readonly ProductRepository _productRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储，用于脱敏展示录入人
    private readonly UserRepository _userRepository;

    // 环节记录仓储
    private readonly StageRecordRepository _stageRepository;

    // 检测报告仓储
    private readonly InspectionRepository _inspectionRepository;

    // 召回仓储
    private readonly RecallRepository _recallRepository;

    // 哈希链仓储
    private readonly HashChainRepository _chainRepository;

    // 哈希链校验服务
    private readonly HashChainService _hashChainService;

    // 批次归属校验
    private readonly BatchService _batchService;

    // 审计日志服务
    private readonly AuditService _auditService;

    // 安全配置，提供二维码站点地址
    private readonly SecurityOptions _securityOptions;

    public TraceService(TraceCodeRepository traceCodeRepository, BatchRepository batchRepository, ProductRepository productRepository,
        SubjectRepository subjectRepository, UserRepository userRepository, StageRecordRepository stageRepository,
        InspectionRepository inspectionRepository, RecallRepository recallRepository, HashChainRepository chainRepository,
        HashChainService hashChainService, BatchService batchService, AuditService auditService, IOptions<SecurityOptions> securityOptions)
    {
        _traceCodeRepository = traceCodeRepository;
        _batchRepository = batchRepository;
        _productRepository = productRepository;
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _stageRepository = stageRepository;
        _inspectionRepository = inspectionRepository;
        _recallRepository = recallRepository;
        _chainRepository = chainRepository;
        _hashChainService = hashChainService;
        _batchService = batchService;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
    }

    // 为批次批量生成溯源码，只有批次归属主体或管理员可以操作
    public async Task<List<TraceCodeDto>> GenerateAsync(long batchId, int count, long userId, string? username, bool isAdmin, CancellationToken cancellationToken = default)
    {
        if (count is < 1 or > 500)
        {
            throw new BusinessException("单次生成数量需在 1~500 之间");
        }

        // 与环节提交、报告上传保持“批次行 → 主体行”的锁顺序，锁内重新确认资质
        await using var transaction = await _batchRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            var batch = await _batchRepository.LockRowAsync(batchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            if (!isAdmin)
            {
                _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

                var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
                SubjectGuard.EnsureApproved(subject, "生成溯源码");

                var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
                if (product == null || product.SubjectId != subject!.Id)
                {
                    await _auditService.ForbiddenAsync(userId, username, "GENERATE_TRACE_CODE", "Trace", "Batch", batchId.ToString(), "尝试为其他主体的批次生成溯源码");
                    throw BusinessException.Forbidden("只有批次归属主体可以生成溯源码");
                }
            }

            var baseUrl = (_securityOptions.PublicBaseUrl ?? string.Empty).TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl) ||
                !Uri.TryCreate(baseUrl, UriKind.Absolute, out var publicUri) ||
                (publicUri.Scheme != Uri.UriSchemeHttp && publicUri.Scheme != Uri.UriSchemeHttps))
            {
                throw BusinessException.Conflict("请先配置消费者可访问的前端溯源地址 Security:PublicBaseUrl");
            }

            var codes = new List<TraceCode>(count);
            for (var index = 0; index < count; index++)
            {
                var code = await GenerateUniqueCodeAsync(cancellationToken);
                codes.Add(new TraceCode
                {
                    BatchId = batch.Id,
                    Code = code,
                    QrContent = $"{baseUrl}/trace?code={Uri.EscapeDataString(code)}",
                    Status = TraceCodeStatus.Active,
                    CreatedAt = DateTime.UtcNow,
                });
            }

            await _traceCodeRepository.AddRangeAsync(codes, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            await _auditService.SuccessAsync(userId, username, "GENERATE_TRACE_CODE", "Trace", "Batch", batchId.ToString(), $"生成 {count} 个溯源码");
            return codes.Select(MapCode).ToList();
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    // 查询批次下的溯源码，仅批次归属主体与监管人员可见
    public async Task<List<TraceCodeDto>> ListCodesAsync(long batchId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        if (!isStaff)
        {
            await _batchService.EnsureVisibleAsync(batch, userId, false, cancellationToken);
        }

        var codes = await _traceCodeRepository.ListByBatchAsync(batchId, cancellationToken);
        return codes.Select(MapCode).ToList();
    }

    // 消费者扫码查询：校验哈希链、记录查询流水并返回脱敏的全流程信息
    public async Task<TraceViewDto> QueryAsync(string? code, string? ip, string? userAgent, CancellationToken cancellationToken = default)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        var queryTime = DateTime.UtcNow;

        if (string.IsNullOrWhiteSpace(normalizedCode) || normalizedCode.Length > 64)
        {
            await WriteQueryRecordAsync(null, null, normalizedCode, ip, userAgent, TraceVerifyResult.InvalidCode, queryTime, cancellationToken);
            throw new BusinessException("溯源码格式不正确", FSSystem.Enum.ResponseCode.NotFound);
        }

        var traceCode = await _traceCodeRepository.FindByCodeAsync(normalizedCode, false, cancellationToken);
        if (traceCode == null || traceCode.Status != TraceCodeStatus.Active)
        {
            await WriteQueryRecordAsync(traceCode?.Id, traceCode?.BatchId, normalizedCode, ip, userAgent, TraceVerifyResult.InvalidCode, queryTime, cancellationToken);
            throw new BusinessException("溯源码不存在或已停用", FSSystem.Enum.ResponseCode.NotFound);
        }

        // 校验、展示与主体/操作人/分类/检测机构名称共用同一份一致性快照
        var snapshot = await _hashChainService.LoadSnapshotAsync(traceCode.BatchId, true, cancellationToken);
        var verify = await _hashChainService.VerifySnapshotAsync(snapshot, false, cancellationToken);
        var verifyResult = verify.ChainValid && verify.BusinessValid ? TraceVerifyResult.Valid : TraceVerifyResult.InvalidChain;

        var view = await BuildViewAsync(traceCode, snapshot, verify, verifyResult, queryTime, cancellationToken);
        await WriteQueryRecordAsync(traceCode.Id, snapshot.Batch.Id, normalizedCode, ip, userAgent, verifyResult, queryTime, cancellationToken);
        return view;
    }

    // 仅执行真伪校验并返回校验报告，供扫码页的“校验摘要”使用
    public async Task<ChainVerifyReportDto> VerifyAsync(string? code, CancellationToken cancellationToken = default)
    {
        var normalizedCode = (code ?? string.Empty).Trim().ToUpperInvariant();
        var traceCode = await _traceCodeRepository.FindByCodeAsync(normalizedCode, false, cancellationToken);
        if (traceCode == null || traceCode.Status != TraceCodeStatus.Active)
        {
            throw BusinessException.NotFound("溯源码不存在或已停用");
        }

        return await _hashChainService.VerifyAsync(traceCode.BatchId, false, cancellationToken);
    }

    // 分页查询扫码记录，供监管端分析查询量
    public async Task<PagedResult<QueryRecordDto>> ListQueryRecordsAsync(QueryRecordQuery query, CancellationToken cancellationToken = default)
    {
        var (items, total) = await _traceCodeRepository.ListQueryRecordsAsync(query, cancellationToken);
        foreach (var item in items)
        {
            item.VerifyResultText = EnumText.TraceVerifyResult(item.VerifyResult);
        }

        return PagedResult<QueryRecordDto>.Create(items, total, query);
    }

    // 组装公开查询结果，隐藏内部标识与个人信息
    private async Task<TraceViewDto> BuildViewAsync(TraceCode traceCode, BatchChainSnapshot snapshot, ChainVerifyReportDto verify,
        TraceVerifyResult verifyResult, DateTime queryTime, CancellationToken cancellationToken)
    {
        var batch = snapshot.Batch;
        var product = snapshot.Product;
        var subjectName = product == null ? string.Empty : snapshot.SubjectNames.GetValueOrDefault(product.SubjectId) ?? string.Empty;
        var categoryName = product == null ? string.Empty : snapshot.CategoryNames.GetValueOrDefault(product.CategoryId) ?? string.Empty;
        var stages = snapshot.Stages.Where(stage => stage.Status == StageRecordStatus.Recorded).ToList();
        var attachments = snapshot.StageAttachments;
        var records = snapshot.Records;
        var evidenceMap = records
            .Where(record => record.BizType == ChainBusinessType.StageRecord)
            .GroupBy(record => record.BizId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(record => record.SeqNo).First());

        var timeline = new List<TimelineItemDto>(stages.Count);
        foreach (var stage in stages)
        {
            var stageSubjectName = snapshot.SubjectNames.GetValueOrDefault(stage.OperatorSubjectId) ?? string.Empty;
            var operatorName = snapshot.UserNames.GetValueOrDefault(stage.OperatorUserId);
            var files = attachments.GetValueOrDefault(stage.Id) ?? [];
            evidenceMap.TryGetValue(stage.Id, out var evidence);

            timeline.Add(new TimelineItemDto
            {
                StageType = stage.StageType,
                StageTypeText = EnumText.StageType(stage.StageType),
                RecordTime = stage.RecordTime,
                SubjectName = stageSubjectName,
                OperatorNameMasked = MaskHelper.Name(operatorName),
                Payload = ParsePayload(stage.PayloadJson),
                Remark = stage.Remark,
                IsCorrection = stage.CorrectsRecordId.HasValue,
                Attachments = files.Select(file => new TraceAttachmentDto
                {
                    FileName = file.OriginalFileName,
                    FileType = file.FileType,
                    FileHashShort = MaskHelper.ShortHash(file.FileHash, 12) ?? string.Empty,
                }).ToList(),
                EvidenceNo = evidence?.EvidenceNo,
                BlockHashShort = MaskHelper.ShortHash(evidence?.BlockHash, 16),
            });
        }

        var inspections = MapInspections(snapshot.Reports, snapshot.SubjectNames);
        var recall = snapshot.Recalls.OrderByDescending(item => item.Id).FirstOrDefault();

        // 链异常时优先展示具体原因（空链、缺少批次创建存证等），业务不一致时展示具体字段问题
        var genericMessages = new HashSet<string>(StringComparer.Ordinal)
        {
            "哈希链完整，业务数据与存证快照一致",
            "哈希链校验失败，存证可能被篡改",
            "业务数据与存证快照存在不一致",
        };
        var specificReason = verify.Messages.FirstOrDefault(message => !genericMessages.Contains(message));
        var chainInvalidReason = verify.Messages.FirstOrDefault(message =>
            !string.Equals(message, "哈希链校验失败，存证可能被篡改", StringComparison.Ordinal));

        return new TraceViewDto
        {
            Code = traceCode.Code,
            CodeStatusText = EnumText.TraceCodeStatus(traceCode.Status),
            BatchNo = batch.BatchNo,
            ProductName = batch.ProductNameSnapshot,
            Spec = batch.SpecSnapshot,
            CategoryName = categoryName,
            SubjectName = subjectName,
            Origin = batch.OriginSnapshot,
            ProductionDate = batch.ProductionDate,
            ExpiryDate = batch.ExpiryDate,
            Quantity = batch.Quantity,
            Unit = batch.Unit,
            VerifyResult = verifyResult,
            VerifyResultText = verifyResult == TraceVerifyResult.Valid
                ? "哈希链完整，校验通过"
                : verify.ChainValid
                    ? "哈希链完整，但业务数据与存证快照不一致"
                    : chainInvalidReason ?? "哈希链校验失败，存证可能被篡改",
            ChainValid = verify.ChainValid,
            BusinessValid = verify.BusinessValid,
            VerifyMessage = verifyResult == TraceVerifyResult.Valid
                ? "哈希链完整，业务数据与存证快照一致"
                : verify.ChainValid
                    ? specificReason == null
                        ? "数据库中的业务字段或附件与存证快照不一致，请谨慎采信"
                        : "业务数据与存证快照不一致：" + MaskHelper.Text(specificReason, 400)
                    : chainInvalidReason ?? "哈希链摘要不连续或摘要被改动，存证可能被篡改",
            EvidenceCount = verify.RecordCount,
            TailHashShort = MaskHelper.ShortHash(verify.TailHash, 16),
            QueriedAt = queryTime,
            Inspections = inspections,
            Recall = recall == null ? null : new RecallBriefDto
            {
                Id = recall.Id,
                RecallNo = recall.RecallNo,
                Reason = recall.Reason,
                Level = recall.Level,
                LevelText = EnumText.RecallLevel(recall.Level),
                Status = recall.Status,
                StatusText = EnumText.RecallStatus(recall.Status),
                CreatedAt = recall.CreatedAt,
                CompletedAt = recall.CompletedAt,
            },
            Timeline = timeline,
        };
    }

    // 查询批次检测报告摘要，检测机构名称来自同一份快照
    private static List<InspectionSummaryDto> MapInspections(IReadOnlyList<InspectionReport> reports,
        IReadOnlyDictionary<long, string> subjectNames)
    {
        var summaries = new List<InspectionSummaryDto>(reports.Count);

        foreach (var report in reports)
        {
            // 未经监管核验的报告不对外展示
            if (report.VerifyStatus != ReportVerifyStatus.Approved)
            {
                continue;
            }

            var agencyName = subjectNames.GetValueOrDefault(report.InspectionSubjectId) ?? string.Empty;
            summaries.Add(new InspectionSummaryDto
            {
                Id = report.Id,
                ReportNo = report.ReportNo,
                ReportName = report.ReportName,
                AgencyName = agencyName,
                InspectedAt = report.InspectedAt,
                Conclusion = report.Conclusion,
                ConclusionText = EnumText.InspectionConclusion(report.Conclusion),
                VerifyStatus = report.VerifyStatus,
                VerifyStatusText = EnumText.ReportVerifyStatus(report.VerifyStatus),
            });
        }

        return summaries;
    }

    // 写入扫码查询记录，无效码同样记录以便追溯
    private async Task WriteQueryRecordAsync(long? traceCodeId, long? batchId, string code, string? ip, string? userAgent,
        TraceVerifyResult result, DateTime queryTime, CancellationToken cancellationToken)
    {
        try
        {
            await _traceCodeRepository.AddQueryRecordAsync(new QueryRecord
            {
                TraceCodeId = traceCodeId,
                BatchId = batchId,
                InputCodeHash = string.IsNullOrWhiteSpace(code) ? null : HashHelper.Sha256Hex(code),
                InputCodeMasked = MaskHelper.Code(code),
                QueryIp = ip,
                UserAgent = MaskHelper.Text(userAgent, 255),
                VerifyResult = result,
                QueryTime = queryTime,
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 查询记录写入失败不影响消费者查看溯源结果
            await _auditService.FailAsync(null, null, "TRACE_QUERY_LOG", "Trace", "QueryRecord", null, ex.Message, "QUERY_LOG_FAILED");
        }
    }

    // 解析业务 JSON 供接口直接输出结构化数据
    private static JsonElement? ParsePayload(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // 生成唯一溯源码，格式为 FT + 日期 + 随机十六进制
    private async Task<string> GenerateUniqueCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var code = $"FT{DateTime.UtcNow:yyyyMMdd}{HashHelper.CreateRandomHex(8).ToUpperInvariant()}";
            if (!await _traceCodeRepository.CodeExistsAsync(code, cancellationToken))
            {
                return code;
            }
        }

        throw new BusinessException("溯源码生成失败，请重试", FSSystem.Enum.ResponseCode.InternalError);
    }

    // 映射溯源码信息
    private static TraceCodeDto MapCode(TraceCode code)
    {
        return new TraceCodeDto
        {
            Id = code.Id,
            BatchId = code.BatchId,
            Code = code.Code,
            QrContent = code.QrContent,
            Status = code.Status,
            StatusText = EnumText.TraceCodeStatus(code.Status),
            CreatedAt = code.CreatedAt,
        };
    }
}

using System.Text.Json;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;

namespace FSSystem.Service;

// 检测报告服务：报告上传、监管核验、报告查询与文件下载
public class InspectionService
{
    // 检测报告仓储
    private readonly InspectionRepository _inspectionRepository;

    // 批次仓储
    private readonly BatchRepository _batchRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储
    private readonly UserRepository _userRepository;

    // 哈希链仓储
    private readonly HashChainRepository _chainRepository;

    // 哈希链服务
    private readonly HashChainService _hashChainService;

    // 文件存储服务
    private readonly FileStorageService _fileStorage;

    // 批次访问范围校验
    private readonly BatchService _batchService;

    // 审计日志服务
    private readonly AuditService _auditService;

    public InspectionService(InspectionRepository inspectionRepository, BatchRepository batchRepository, SubjectRepository subjectRepository,
        UserRepository userRepository, HashChainRepository chainRepository,
        HashChainService hashChainService, FileStorageService fileStorage, BatchService batchService, AuditService auditService)
    {
        _inspectionRepository = inspectionRepository;
        _batchRepository = batchRepository;
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _chainRepository = chainRepository;
        _hashChainService = hashChainService;
        _fileStorage = fileStorage;
        _batchService = batchService;
        _auditService = auditService;
    }

    // 检测机构上传检测报告，并把报告快照写入哈希链
    public async Task<long> SubmitAsync(long userId, string? username, InspectionSubmitRequest request, IFormFile? file, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(request.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

        if (subject.SubjectType != SubjectType.InspectionAgency)
        {
            throw BusinessException.Forbidden("只有检测机构可以上传检测报告");
        }

        if (subject.AuditStatus != SubjectAuditStatus.Approved)
        {
            throw BusinessException.Forbidden("检测机构资质尚未审核通过");
        }

        // 检测机构必须已被授权参与该批次
        if (!await _batchRepository.HasAuthorizedParticipantAsync(batch.Id, subject.Id, cancellationToken))
        {
            throw BusinessException.Forbidden("尚未获得该批次的检测授权，请联系批次归属主体授权");
        }

        if (!System.Enum.IsDefined(request.Conclusion) || request.Conclusion == InspectionConclusion.Pending)
        {
            throw new BusinessException("请给出明确的检测结论");
        }

        if (request.InspectedAt is null)
        {
            throw new BusinessException("请选择检测时间");
        }

        var inspectedAt = NormalizeToUtc(request.InspectedAt.Value);
        if (inspectedAt.Year < 2000)
        {
            throw new BusinessException("检测时间不合理，请选择 2000 年之后的时间");
        }

        if (inspectedAt > DateTime.UtcNow.AddMinutes(5))
        {
            throw new BusinessException("检测时间不能晚于当前时间");
        }

        ValidateItemsJson(request.ItemsJson);

        var reportNo = request.ReportNo.Trim();
        if (await _inspectionRepository.ReportNoExistsAsync(reportNo, cancellationToken))
        {
            throw BusinessException.Conflict("报告编号已存在");
        }

        StoredFile? stored = null;
        InspectionReport? report = null;
        await using var transaction = await _inspectionRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 与参与授权撤销共用批次行锁，持锁后重新确认检测授权
            var lockedBatch = await _batchRepository.LockRowAsync(batch.Id, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 再锁定主体行，重新读取资质状态，避免排队期间资质被驳回或改回待审核
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var lockedSubject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            if (lockedSubject.SubjectType != SubjectType.InspectionAgency)
            {
                throw BusinessException.Forbidden("只有检测机构可以上传检测报告");
            }

            if (lockedSubject.AuditStatus != SubjectAuditStatus.Approved)
            {
                throw BusinessException.Forbidden("检测机构资质未通过审核或已失效");
            }

            if (!await _batchRepository.HasAuthorizedParticipantAsync(lockedBatch.Id, lockedSubject.Id, cancellationToken))
            {
                throw BusinessException.Forbidden("尚未获得该批次的检测授权，请联系批次归属主体授权");
            }

            // 授权与资质确认后再落盘，后续失败统一清理本次文件
            stored = await _fileStorage.SaveAsync(file, FileCategory.Any, cancellationToken);
            report = new InspectionReport
            {
                BatchId = lockedBatch.Id,
                ReportNo = reportNo,
                ReportName = request.ReportName.Trim(),
                InspectionSubjectId = lockedSubject.Id,
                InspectedAt = inspectedAt,
                Conclusion = request.Conclusion,
                ItemsJson = string.IsNullOrWhiteSpace(request.ItemsJson) ? null : CanonicalJson.Normalize(request.ItemsJson),
                OriginalFileName = stored.OriginalFileName,
                StoredFileName = stored.StoredFileName,
                FilePath = stored.RelativePath,
                FileType = stored.FileType,
                FileSize = stored.FileSize,
                FileHash = stored.FileHash,
                UploadedBy = userId,
                UploadedAt = DateTime.UtcNow,
                VerifyStatus = ReportVerifyStatus.Pending,
            };

            await _inspectionRepository.AddAsync(report, cancellationToken);
            var payload = HashChainService.BuildReportPayload(report);
            await _hashChainService.AppendAsync(report.BatchId, ChainBusinessType.InspectionReport, report.Id, payload, userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch (Exception ex)
        {
            if (!committed)
            {
                try
                {
                    // 回滚与文件清理不能依赖已取消的请求令牌，否则取消时可能遗留孤儿文件
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch
                {
                    // 回滚异常仍需继续清理文件
                }

                if (stored != null)
                {
                    _fileStorage.Delete(stored.RelativePath);
                }
            }

            if (ex is BusinessException)
            {
                throw;
            }

            await _auditService.FailAsync(userId, username, "SUBMIT_INSPECTION", "Inspection", "InspectionReport", null, ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("检测报告提交失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }

        await _auditService.SuccessAsync(userId, username, "SUBMIT_INSPECTION", "Inspection", "InspectionReport", report!.Id.ToString(), $"上传检测报告 {report.ReportNo}");
        return report!.Id;
    }

    // 监管人员核验检测报告，每份报告只允许核验一次
    public async Task VerifyAsync(long reportId, long regulatorId, string? regulatorName, InspectionVerifyRequest request, CancellationToken cancellationToken = default)
    {
        var snapshot = await _inspectionRepository.FindAsync(reportId, false, cancellationToken)
            ?? throw BusinessException.NotFound("检测报告不存在");

        if (snapshot.VerifyStatus != ReportVerifyStatus.Pending)
        {
            throw BusinessException.Conflict("该报告已完成核验，不能重复核验");
        }

        // 核验结论必须显式提供，不能把遗漏字段当成驳回
        var approved = request.Approved
            ?? throw new BusinessException("请选择核验结论");

        var status = approved ? ReportVerifyStatus.Approved : ReportVerifyStatus.Rejected;
        var remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim();
        var verifiedAt = DateTime.UtcNow;

        await using var transaction = await _inspectionRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 锁批次行后做条件更新，保证并发核验只有一次成功
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            var marked = await _inspectionRepository.TryMarkVerifiedAsync(reportId, status, remark, regulatorId, verifiedAt, cancellationToken);
            if (!marked)
            {
                throw BusinessException.Conflict("该报告已被核验，请勿重复操作");
            }

            var report = await _inspectionRepository.FindAsync(reportId, false, cancellationToken)
                ?? throw BusinessException.NotFound("检测报告不存在");
            var payload = HashChainService.BuildReportVerifyPayload(report);
            await _hashChainService.AppendAsync(report.BatchId, ChainBusinessType.ReportVerification, report.Id, payload, regulatorId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            await _auditService.FailAsync(regulatorId, regulatorName, "VERIFY_INSPECTION", "Inspection", "InspectionReport", reportId.ToString(), ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("报告核验失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        await _auditService.SuccessAsync(regulatorId, regulatorName, "VERIFY_INSPECTION", "Inspection", "InspectionReport", reportId.ToString(),
            $"报告 {snapshot.ReportNo} 核验结果：{EnumText.ReportVerifyStatus(status)}");
    }

    // 分页查询检测报告，检测机构只能看到自己出具的报告
    public async Task<PagedResult<InspectionReportDto>> ListAsync(InspectionQuery query, bool isStaff, long userId, CancellationToken cancellationToken = default)
    {
        long? agencySubjectId = null;
        if (!isStaff)
        {
            var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            if (subject.SubjectType != SubjectType.InspectionAgency)
            {
                throw BusinessException.Forbidden("只有检测机构可以查看报告列表");
            }

            agencySubjectId = subject.Id;
        }

        var (items, total) = await _inspectionRepository.ListAsync(query, agencySubjectId, cancellationToken);
        foreach (var item in items)
        {
            item.ConclusionText = EnumText.InspectionConclusion(item.Conclusion);
            item.VerifyStatusText = EnumText.ReportVerifyStatus(item.VerifyStatus);
        }

        return PagedResult<InspectionReportDto>.Create(items, total, query);
    }

    // 查询检测报告详情，批次相关账号与监管人员可见
    public async Task<InspectionReportDto> GetAsync(long reportId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var report = await _inspectionRepository.FindAsync(reportId, false, cancellationToken)
            ?? throw BusinessException.NotFound("检测报告不存在");

        await EnsureVisibleAsync(report, userId, isStaff, cancellationToken);

        var batch = await _batchRepository.FindAsync(report.BatchId, false, cancellationToken);
        var agency = await _subjectRepository.FindByIdAsync(report.InspectionSubjectId, false, cancellationToken);
        var uploader = await _userRepository.FindByIdAsync(report.UploadedBy, false, cancellationToken);
        var verifier = report.VerifiedBy.HasValue ? await _userRepository.FindByIdAsync(report.VerifiedBy.Value, false, cancellationToken) : null;
        var evidence = await _chainRepository.FindByBizAsync(report.BatchId, ChainBusinessType.InspectionReport, report.Id, cancellationToken);

        return new InspectionReportDto
        {
            Id = report.Id,
            BatchId = report.BatchId,
            BatchNo = batch?.BatchNo ?? string.Empty,
            ProductName = batch?.ProductNameSnapshot ?? string.Empty,
            ReportNo = report.ReportNo,
            ReportName = report.ReportName,
            InspectionSubjectId = report.InspectionSubjectId,
            AgencyName = agency?.Name ?? string.Empty,
            InspectedAt = report.InspectedAt,
            Conclusion = report.Conclusion,
            ConclusionText = EnumText.InspectionConclusion(report.Conclusion),
            ItemsJson = report.ItemsJson,
            OriginalFileName = report.OriginalFileName,
            FileType = report.FileType,
            FileSize = report.FileSize,
            FileHashShort = MaskHelper.ShortHash(report.FileHash, 12) ?? string.Empty,
            UploadedByName = uploader?.RealName ?? uploader?.Username ?? string.Empty,
            UploadedAt = report.UploadedAt,
            VerifyStatus = report.VerifyStatus,
            VerifyStatusText = EnumText.ReportVerifyStatus(report.VerifyStatus),
            VerifyRemark = report.VerifyRemark,
            VerifiedByName = verifier?.RealName ?? verifier?.Username,
            VerifiedAt = report.VerifiedAt,
            DownloadUrl = $"/api/inspections/{report.Id}/file",
            EvidenceNo = evidence?.EvidenceNo,
        };
    }

    // 下载报告文件，先校验访问权限
    public async Task<(Stream Stream, string FileName, string ContentType)> DownloadAsync(long reportId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var report = await _inspectionRepository.FindAsync(reportId, false, cancellationToken)
            ?? throw BusinessException.NotFound("检测报告不存在");

        await EnsureVisibleAsync(report, userId, isStaff, cancellationToken);

        var (stream, _) = _fileStorage.OpenRead(report.FilePath);
        return (stream, report.OriginalFileName, GetContentType(report.FileType));
    }

    // 判断报告对当前账号是否可见，监管人员、出具机构与批次相关账号可见
    private async Task EnsureVisibleAsync(InspectionReport report, long userId, bool isStaff, CancellationToken cancellationToken)
    {
        if (isStaff)
        {
            return;
        }

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        if (subject != null && subject.Id == report.InspectionSubjectId)
        {
            return;
        }

        var batch = await _batchRepository.FindAsync(report.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");
        await _batchService.EnsureVisibleAsync(batch, userId, false, cancellationToken);
    }

    // 校验检测项目 JSON 必须是对象或数组
    private static void ValidateItemsJson(string? itemsJson)
    {
        if (string.IsNullOrWhiteSpace(itemsJson))
        {
            return;
        }

        if (itemsJson.Length > 20000)
        {
            throw new BusinessException("检测项目数据不能超过 20000 个字符");
        }

        try
        {
            using var document = JsonDocument.Parse(itemsJson, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array))
            {
                throw new BusinessException("检测项目数据必须是 JSON 对象或数组");
            }
        }
        catch (JsonException)
        {
            throw new BusinessException("检测项目数据不是合法的 JSON");
        }
    }

    // 时间统一按 UTC 保存
    private static DateTime NormalizeToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };
    }

    // 根据扩展名返回下载内容类型
    private static string GetContentType(string extension)
    {
        return extension.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream",
        };
    }
}

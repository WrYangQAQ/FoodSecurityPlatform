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

// 溯源信息采集服务：环节草稿、附件上传、提交存证与时间线查询
public class StageRecordService
{
    // 环节记录仓储
    private readonly StageRecordRepository _stageRepository;

    // 批次仓储
    private readonly BatchRepository _batchRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储，用于补全录入人姓名
    private readonly UserRepository _userRepository;

    // 哈希链仓储，用于回填环节对应的存证
    private readonly HashChainRepository _chainRepository;

    // 哈希链服务
    private readonly HashChainService _hashChainService;

    // 文件存储服务
    private readonly FileStorageService _fileStorage;

    // 批次访问范围校验
    private readonly BatchService _batchService;

    // 审计日志服务
    private readonly AuditService _auditService;

    // 文件存储配置
    private readonly FileStorageOptions _fileOptions;

    public StageRecordService(StageRecordRepository stageRepository, BatchRepository batchRepository, SubjectRepository subjectRepository,
        UserRepository userRepository, HashChainRepository chainRepository, HashChainService hashChainService, FileStorageService fileStorage,
        BatchService batchService, AuditService auditService, IOptions<FileStorageOptions> fileOptions)
    {
        _stageRepository = stageRepository;
        _batchRepository = batchRepository;
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _chainRepository = chainRepository;
        _hashChainService = hashChainService;
        _fileStorage = fileStorage;
        _batchService = batchService;
        _auditService = auditService;
        _fileOptions = fileOptions.Value;
    }

    // 新增环节记录，可选择立即提交存证；更正记录通过 CorrectsRecordId 指向原记录
    public async Task<long> CreateAsync(long userId, string? username, StageRecordCreateRequest request, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(request.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

        // 资质失效后禁止继续录入环节
        if (subject.AuditStatus != SubjectAuditStatus.Approved)
        {
            throw BusinessException.Forbidden("主体资质未通过审核或已失效，暂不能录入环节");
        }

        EnsureStageRole(subject.Id, request.StageType, await _batchRepository.ListParticipantsAsync(batch.Id, cancellationToken));

        if (!System.Enum.IsDefined(request.StageType))
        {
            throw new BusinessException("环节类型不合法");
        }

        ValidatePayload(request.PayloadJson);
        if (request.RecordTime is null)
        {
            throw new BusinessException("请选择环节发生时间");
        }

        var recordTime = NormalizeToUtc(request.RecordTime.Value);
        ValidateRecordTime(recordTime);

        if (request.CorrectsRecordId.HasValue)
        {
            var original = await _stageRepository.FindAsync(request.CorrectsRecordId.Value, false, cancellationToken)
                ?? throw BusinessException.NotFound("被更正的环节记录不存在");

            if (original.BatchId != batch.Id)
            {
                throw new BusinessException("更正记录必须与原记录属于同一批次");
            }

            if (original.Status != StageRecordStatus.Recorded)
            {
                throw BusinessException.Conflict("只能更正已存证的环节记录");
            }

            // 更正只针对同一环节，不能借更正记录切换到其他环节类型
            if (original.StageType != request.StageType)
            {
                throw new BusinessException("更正记录必须与原记录的环节类型一致");
            }
        }

        var record = new StageRecord
        {
            BatchId = batch.Id,
            StageType = request.StageType,
            RecordTime = recordTime,
            OperatorUserId = userId,
            OperatorSubjectId = subject.Id,
            PayloadJson = CanonicalJson.Normalize(request.PayloadJson),
            Status = StageRecordStatus.Draft,
            CorrectsRecordId = request.CorrectsRecordId,
            Remark = NormalizeOptional(request.Remark),
            CreatedAt = DateTime.UtcNow,
        };

        // 草稿落库也在批次锁和主体锁内完成，锁内重新确认资质与授权
        await using (var transaction = await _stageRepository.BeginTransactionAsync(cancellationToken))
        {
            try
            {
                _ = await _batchRepository.LockRowAsync(batch.Id, cancellationToken)
                    ?? throw BusinessException.NotFound("批次不存在");

                _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

                var lockedSubject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
                SubjectGuard.EnsureApproved(lockedSubject, "录入环节");
                EnsureStageRole(lockedSubject!.Id, request.StageType, await _batchRepository.ListParticipantsAsync(batch.Id, cancellationToken));
                record.OperatorSubjectId = lockedSubject.Id;

                await _stageRepository.AddAsync(record, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }

        if (request.Submit)
        {
            try
            {
                await SubmitAsync(record.Id, userId, username, cancellationToken);
            }
            catch
            {
                // 创建并立即提交作为一个整体：提交失败时在批次锁内删除仍为草稿且无存证的记录
                try
                {
                    await using var cleanupTransaction = await _stageRepository.BeginTransactionAsync(CancellationToken.None);
                    var lockedBatch = await _batchRepository.LockRowAsync(record.BatchId, CancellationToken.None);
                    if (lockedBatch != null)
                    {
                        await _stageRepository.DeleteDraftIfNoEvidenceAsync(record.Id, CancellationToken.None);
                    }

                    await cleanupTransaction.CommitAsync(CancellationToken.None);
                }
                catch
                {
                    // 清理失败不覆盖原始提交错误
                }

                throw;
            }
        }
        else
        {
            await _auditService.SuccessAsync(userId, username, "CREATE_STAGE_DRAFT", "Stage", "StageRecord", record.Id.ToString(), $"创建环节草稿：{EnumText.StageType(record.StageType)}");
        }

        return record.Id;
    }

    // 修改环节草稿，已存证的记录禁止修改
    public async Task UpdateDraftAsync(long id, long userId, string? username, StageRecordUpdateRequest request, CancellationToken cancellationToken = default)
    {
        var snapshot = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");
        EnsureOperator(snapshot, userId);

        // 与提交操作共用批次行锁，避免“读取草稿后提交”与“修改草稿”并发覆盖
        await using var transaction = await _stageRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 锁主体行后重新读取，避免修改草稿期间资质被并发驳回
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var record = await _stageRepository.FindAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("环节记录不存在");

            EnsureOperator(record, userId);
            if (record.Status != StageRecordStatus.Draft)
            {
                throw BusinessException.Conflict("已存证的环节记录不允许修改，请提交更正记录");
            }

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
            SubjectGuard.EnsureApproved(subject, "修改环节记录");

            if (request.StageType.HasValue)
            {
                if (!System.Enum.IsDefined(request.StageType.Value))
                {
                    throw new BusinessException("环节类型不合法");
                }

                // 更正草稿的环节类型必须与被更正记录一致
                if (record.CorrectsRecordId.HasValue)
                {
                    var original = await _stageRepository.FindAsync(record.CorrectsRecordId.Value, false, cancellationToken)
                        ?? throw BusinessException.NotFound("被更正的环节记录不存在");
                    if (original.StageType != request.StageType.Value)
                    {
                        throw new BusinessException("更正记录必须与原记录的环节类型一致");
                    }
                }

                EnsureStageRole(subject!.Id, request.StageType.Value, await _batchRepository.ListParticipantsAsync(record.BatchId, cancellationToken));
                record.StageType = request.StageType.Value;
            }

            if (request.RecordTime.HasValue)
            {
                var updatedRecordTime = NormalizeToUtc(request.RecordTime.Value);
                ValidateRecordTime(updatedRecordTime);
                record.RecordTime = updatedRecordTime;
            }

            if (request.PayloadJson != null)
            {
                ValidatePayload(request.PayloadJson);
                record.PayloadJson = CanonicalJson.Normalize(request.PayloadJson);
            }

            if (request.Remark != null)
            {
                record.Remark = NormalizeOptional(request.Remark);
            }

            await _stageRepository.UpdateAsync(record, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        await _auditService.SuccessAsync(userId, username, "UPDATE_STAGE_DRAFT", "Stage", "StageRecord", id.ToString(), "修改环节草稿");
    }

    // 为环节草稿上传附件，数量和类型受配置限制
    public async Task<StageAttachmentDto> AddAttachmentAsync(long id, long userId, string? username, IFormFile? file, CancellationToken cancellationToken = default)
    {
        var snapshot = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");
        EnsureOperator(snapshot, userId);

        StoredFile? stored = null;
        StageAttachment? attachment = null;        await using var transaction = await _stageRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 锁主体行后重新读取，避免上传附件期间资质被并发驳回
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var record = await _stageRepository.FindAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("环节记录不存在");
            EnsureOperator(record, userId);
            if (record.Status != StageRecordStatus.Draft)
            {
                throw BusinessException.Conflict("已存证的环节记录不允许增加附件");
            }

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
            SubjectGuard.EnsureApproved(subject, "上传环节附件");

            var count = await _stageRepository.CountAttachmentsAsync(id, cancellationToken);
            if (count >= Math.Max(1, _fileOptions.MaxAttachmentsPerStage))
            {
                throw new BusinessException($"单个环节最多上传 {_fileOptions.MaxAttachmentsPerStage} 个附件");
            }

            stored = await _fileStorage.SaveAsync(file, FileCategory.Any, cancellationToken);
            attachment = new StageAttachment
            {
                StageRecordId = record.Id,
                OriginalFileName = stored.OriginalFileName,
                StoredFileName = stored.StoredFileName,
                FilePath = stored.RelativePath,
                FileType = stored.FileType,
                FileSize = stored.FileSize,
                FileHash = stored.FileHash,
                UploadedAt = DateTime.UtcNow,
            };

            await _stageRepository.AddAttachmentAsync(attachment, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch
        {
            if (!committed)
            {
                try
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                }
                catch
                {
                    // 回滚异常仍需继续清理已保存的附件文件
                }

                if (stored != null)
                {
                    _fileStorage.Delete(stored.RelativePath);
                }
            }

            throw;
        }

        await _auditService.SuccessAsync(userId, username, "ADD_STAGE_ATTACHMENT", "Stage", "StageRecord", id.ToString(), $"上传附件 {attachment!.OriginalFileName}");
        return MapAttachment(attachment!);
    }

    // 删除环节草稿的附件，同时清理磁盘文件
    public async Task DeleteAttachmentAsync(long id, long attachmentId, long userId, string? username, CancellationToken cancellationToken = default)
    {
        var snapshot = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");
        EnsureOperator(snapshot, userId);

        StageAttachment? attachment;
        await using var transaction = await _stageRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 锁主体行后重新读取，避免删除附件期间资质被并发驳回
            _ = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");

            var record = await _stageRepository.FindAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("环节记录不存在");
            EnsureOperator(record, userId);
            if (record.Status != StageRecordStatus.Draft)
            {
                throw BusinessException.Conflict("已存证的环节记录不允许删除附件");
            }

            var subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
            SubjectGuard.EnsureApproved(subject, "删除环节附件");

            attachment = await _stageRepository.FindAttachmentAsync(attachmentId, true, cancellationToken)
                ?? throw BusinessException.NotFound("附件不存在");
            if (attachment.StageRecordId != record.Id)
            {
                throw BusinessException.Forbidden("附件不属于该环节记录");
            }

            await _stageRepository.RemoveAttachmentAsync(attachment, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        _fileStorage.Delete(attachment.FilePath);
        await _auditService.SuccessAsync(userId, username, "DELETE_STAGE_ATTACHMENT", "Stage", "StageRecord", id.ToString(), $"删除附件 {attachment.OriginalFileName}");
    }

    // 提交草稿：写入哈希链并把记录置为已存证，二者在同一事务内完成
    public async Task SubmitAsync(long id, long userId, string? username, CancellationToken cancellationToken = default)
    {
        var snapshot = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");
        EnsureOperator(snapshot, userId);
        if (snapshot.Status == StageRecordStatus.Recorded)
        {
            throw BusinessException.Conflict("该环节记录已存证，不能重复提交");
        }

        await using var transaction = await _stageRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        var stageTypeText = string.Empty;
        try
        {
            // 先锁批次行，再对环节状态做条件更新，保证并发提交只有一次成功
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 取得锁后重新读取草稿，后续授权、内容校验与上链必须使用同一份最新数据
            var record = await _stageRepository.FindAsync(id, true, cancellationToken)
                ?? throw BusinessException.NotFound("环节记录不存在");
            EnsureOperator(record, userId);
            if (record.Status != StageRecordStatus.Draft)
            {
                throw BusinessException.Conflict("该环节记录已被提交，请勿重复操作");
            }

            var subject = await _subjectRepository.LockByUserIdAsync(userId, cancellationToken);
            if (subject == null)
            {
                throw BusinessException.Forbidden("当前账号未关联主体档案");
            }

            // 锁内重新读取主体，资质在校验与上链期间不能被并发驳回或改回待审核
            subject = await _subjectRepository.FindByUserIdAsync(userId, true, cancellationToken);
            SubjectGuard.EnsureApproved(subject, "提交环节存证");

            EnsureStageRole(subject!.Id, record.StageType, await _batchRepository.ListParticipantsAsync(record.BatchId, cancellationToken));
            ValidatePayload(record.PayloadJson);
            stageTypeText = EnumText.StageType(record.StageType);

            var marked = await _stageRepository.TryMarkRecordedAsync(id, userId, cancellationToken);
            if (!marked)
            {
                throw BusinessException.Conflict("该环节记录已被提交，请勿重复操作");
            }

            // 条件更新后重新读取记录与附件，按最终数据生成快照
            var latest = await _stageRepository.FindAsync(id, false, cancellationToken)
                ?? throw BusinessException.NotFound("环节记录不存在");
            var attachments = await _stageRepository.ListAttachmentsByStagesAsync([latest.Id], cancellationToken);
            var payload = HashChainService.BuildStagePayload(latest, attachments.GetValueOrDefault(latest.Id) ?? []);
            await _hashChainService.AppendAsync(latest.BatchId, ChainBusinessType.StageRecord, latest.Id, payload, userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            await _auditService.FailAsync(userId, username, "SUBMIT_STAGE", "Stage", "StageRecord", id.ToString(), ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("环节存证失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        await _auditService.SuccessAsync(userId, username, "SUBMIT_STAGE", "Stage", "StageRecord", id.ToString(), $"提交环节存证：{stageTypeText}");
    }

    // 查询批次下的环节时间线，其他人只能看到已存证记录
    public async Task<List<StageRecordDto>> ListByBatchAsync(long batchId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");
        await _batchService.EnsureVisibleAsync(batch, userId, isStaff, cancellationToken);

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        var records = await _stageRepository.ListByBatchAsync(batchId, true, cancellationToken);
        var attachments = await _stageRepository.ListAttachmentsByStagesAsync(records.Select(record => record.Id).ToArray(), cancellationToken);
        var result = new List<StageRecordDto>(records.Count);

        foreach (var record in records)
        {
            // 草稿只对录入主体本人可见
            if (record.Status == StageRecordStatus.Draft && !isStaff && record.OperatorSubjectId != subject?.Id)
            {
                continue;
            }

            result.Add(await MapAsync(record, attachments.GetValueOrDefault(record.Id) ?? [], cancellationToken));
        }

        return result;
    }

    // 查询单个环节记录详情
    public async Task<StageRecordDto> GetAsync(long id, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var record = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");

        var batch = await _batchRepository.FindAsync(record.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");
        await _batchService.EnsureVisibleAsync(batch, userId, isStaff, cancellationToken);

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        if (record.Status == StageRecordStatus.Draft && !isStaff && record.OperatorSubjectId != subject?.Id)
        {
            throw BusinessException.Forbidden("无权查看其他主体的环节草稿");
        }

        var attachments = await _stageRepository.ListAttachmentsByStagesAsync([record.Id], cancellationToken);
        return await MapAsync(record, attachments.GetValueOrDefault(record.Id) ?? [], cancellationToken);
    }

    // 下载环节附件，先校验批次访问权限
    public async Task<(Stream Stream, string FileName, string ContentType)> DownloadAttachmentAsync(long id, long attachmentId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var record = await _stageRepository.FindAsync(id, false, cancellationToken)
            ?? throw BusinessException.NotFound("环节记录不存在");
        var batch = await _batchRepository.FindAsync(record.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");
        await _batchService.EnsureVisibleAsync(batch, userId, isStaff, cancellationToken);

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        if (record.Status == StageRecordStatus.Draft && !isStaff && record.OperatorSubjectId != subject?.Id)
        {
            throw BusinessException.Forbidden("无权下载该附件");
        }

        var attachment = await _stageRepository.FindAttachmentAsync(attachmentId, false, cancellationToken)
            ?? throw BusinessException.NotFound("附件不存在");
        if (attachment.StageRecordId != record.Id)
        {
            throw BusinessException.Forbidden("附件不属于该环节记录");
        }

        var (stream, _) = _fileStorage.OpenRead(attachment.FilePath);
        return (stream, attachment.OriginalFileName, GetContentType(attachment.FileType));
    }

    // 把环节实体映射为接口输出模型，并补齐存证与附件信息
    private async Task<StageRecordDto> MapAsync(StageRecord record, List<StageAttachment> attachments, CancellationToken cancellationToken)
    {
        var subject = await _subjectRepository.FindByIdAsync(record.OperatorSubjectId, false, cancellationToken);
        var operatorUser = await _userRepository.FindByIdAsync(record.OperatorUserId, false, cancellationToken);

        JsonElement? payload = null;
        try
        {
            using var document = JsonDocument.Parse(record.PayloadJson);
            payload = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            payload = null;
        }

        var evidence = await _chainRepository.FindByBizAsync(record.BatchId, ChainBusinessType.StageRecord, record.Id, cancellationToken);

        return new StageRecordDto
        {
            Id = record.Id,
            BatchId = record.BatchId,
            StageType = record.StageType,
            StageTypeText = EnumText.StageType(record.StageType),
            RecordTime = record.RecordTime,
            OperatorUserId = record.OperatorUserId,
            OperatorName = operatorUser?.RealName ?? operatorUser?.Username ?? string.Empty,
            OperatorSubjectId = record.OperatorSubjectId,
            OperatorSubjectName = subject?.Name ?? string.Empty,
            Payload = payload,
            PayloadJson = record.PayloadJson,
            Status = record.Status,
            StatusText = EnumText.StageRecordStatus(record.Status),
            CorrectsRecordId = record.CorrectsRecordId,
            Remark = record.Remark,
            CreatedAt = record.CreatedAt,
            Attachments = attachments.Select(MapAttachment).ToList(),
            Evidence = evidence == null ? null : new StageEvidenceDto
            {
                EvidenceNo = evidence.EvidenceNo,
                SeqNo = evidence.SeqNo,
                BlockHash = evidence.BlockHash,
                CreatedAt = evidence.CreatedAt,
            },
        };
    }

    // 映射附件信息
    private static StageAttachmentDto MapAttachment(StageAttachment attachment)
    {
        return new StageAttachmentDto
        {
            Id = attachment.Id,
            OriginalFileName = attachment.OriginalFileName,
            FileType = attachment.FileType,
            FileSize = attachment.FileSize,
            FileHashShort = MaskHelper.ShortHash(attachment.FileHash, 12) ?? string.Empty,
            UploadedAt = attachment.UploadedAt,
            DownloadUrl = $"/api/stages/{attachment.StageRecordId}/attachments/{attachment.Id}/file",
        };
    }

    // 校验只有录入人本人可以修改草稿
    private static void EnsureOperator(StageRecord record, long userId)
    {
        if (record.OperatorUserId != userId)
        {
            throw BusinessException.Forbidden("只有录入人可以修改该环节记录");
        }
    }

    // 校验录入主体在批次中拥有与环节类型匹配的授权
    private static void EnsureStageRole(long subjectId, StageType stageType, List<ParticipantDto> participants)
    {
        var roles = stageType switch
        {
            StageType.Farming or StageType.AgriculturalInput => new[] { BatchParticipantRole.Farmer },
            StageType.Processing => new[] { BatchParticipantRole.Processor },
            StageType.Storage => new[] { BatchParticipantRole.Warehouse },
            StageType.Logistics => new[] { BatchParticipantRole.Logistics },
            _ => Array.Empty<BatchParticipantRole>(),
        };

        if (roles.Length == 0)
        {
            throw new BusinessException("环节类型不合法");
        }

        var authorized = participants.Any(item => item.SubjectId == subjectId
            && item.Status == BatchParticipantStatus.Authorized
            && roles.Contains(item.RoleInBatch));

        if (!authorized)
        {
            throw BusinessException.Forbidden("当前主体未获得该环节的录入授权，请联系批次归属主体授权");
        }
    }

    // 校验环节业务数据是合法 JSON 对象
    private static void ValidatePayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            throw new BusinessException("环节业务数据不能为空");
        }

        if (payloadJson.Length > 20000)
        {
            throw new BusinessException("环节业务数据不能超过 20000 个字符");
        }

        try
        {
            using var document = JsonDocument.Parse(payloadJson, new JsonDocumentOptions { MaxDepth = 16 });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new BusinessException("环节业务数据必须是 JSON 对象");
            }
        }
        catch (JsonException)
        {
            throw new BusinessException("环节业务数据不是合法的 JSON");
        }
    }

    // 时间统一按 UTC 保存，未带时区的时间按 UTC 解释
    // 校验环节发生时间，拒绝默认值、过早日期和明显未来时间
    private static void ValidateRecordTime(DateTime recordTime)
    {
        if (recordTime.Year < 2000)
        {
            throw new BusinessException("环节发生时间不合理，请选择 2000 年之后的时间");
        }

        if (recordTime > DateTime.UtcNow.AddDays(1))
        {
            throw new BusinessException("环节发生时间不能晚于当前时间");
        }
    }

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

    // 可选字段做去空格与空值规范化
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

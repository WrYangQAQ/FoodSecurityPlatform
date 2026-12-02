using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Service;

// 批次服务：批次登记、参与主体授权、批次详情与访问范围控制
public class BatchService
{
    // 批次仓储
    private readonly BatchRepository _batchRepository;

    // 产品仓储
    private readonly ProductRepository _productRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 用户仓储
    private readonly UserRepository _userRepository;

    // 检测报告仓储
    private readonly InspectionRepository _inspectionRepository;

    // 召回仓储
    private readonly RecallRepository _recallRepository;

    // 哈希链服务
    private readonly HashChainService _hashChainService;

    // 审计日志服务
    private readonly AuditService _auditService;

    public BatchService(BatchRepository batchRepository, ProductRepository productRepository, SubjectRepository subjectRepository,
        UserRepository userRepository, InspectionRepository inspectionRepository, RecallRepository recallRepository,
        HashChainService hashChainService, AuditService auditService)
    {
        _batchRepository = batchRepository;
        _productRepository = productRepository;
        _subjectRepository = subjectRepository;
        _userRepository = userRepository;
        _inspectionRepository = inspectionRepository;
        _recallRepository = recallRepository;
        _hashChainService = hashChainService;
        _auditService = auditService;
    }

    // 登记新批次，创建的同时写入批次存证并授权生产主体参与
    public async Task<long> CreateAsync(long userId, string? username, bool isAdmin, BatchCreateRequest request, CancellationToken cancellationToken = default)
    {
        ValidateDates(request);

        await using var transaction = await _batchRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            // 先锁主体行，再锁产品行，与产品修改/上下架保持一致的锁顺序
            var productSnapshot = await _productRepository.FindAsync(request.ProductId, false, cancellationToken)
                ?? throw BusinessException.NotFound("产品不存在");

            _ = await _subjectRepository.LockByIdAsync(productSnapshot.SubjectId, cancellationToken)
                ?? throw BusinessException.NotFound("产品归属主体不存在");

            var subject = await _subjectRepository.FindByIdAsync(productSnapshot.SubjectId, true, cancellationToken)
                ?? throw BusinessException.NotFound("产品归属主体不存在");

            var product = await _productRepository.LockRowAsync(request.ProductId, cancellationToken)
                ?? throw BusinessException.NotFound("产品不存在");

            if (!product.Enabled)
            {
                throw BusinessException.Conflict("产品已停用，不能登记批次");
            }

            // 非管理员必须是产品归属主体的账号，并在锁内重新确认资质
            if (!isAdmin)
            {
                var ownSubject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
                if (ownSubject.Id != subject.Id)
                {
                    await _auditService.ForbiddenAsync(userId, username, "CREATE_BATCH", "Batch", "Product", product.Id.ToString(), "尝试为其他主体的产品登记批次");
                    throw BusinessException.Forbidden("只能为自己主体的产品登记批次");
                }

                if (subject.AuditStatus != SubjectAuditStatus.Approved)
                {
                    throw BusinessException.Forbidden("主体资质尚未审核通过，暂不能登记批次");
                }
            }

            var batchNo = string.IsNullOrWhiteSpace(request.BatchNo)
                ? await GenerateBatchNoAsync(cancellationToken)
                : request.BatchNo.Trim();

            if (await _batchRepository.BatchNoExistsAsync(batchNo, cancellationToken))
            {
                throw BusinessException.Conflict("批次号已存在");
            }

            var batch = new Batch
            {
                ProductId = product.Id,
                BatchNo = batchNo,
                ProductionDate = request.ProductionDate!.Value,
                ExpiryDate = request.ExpiryDate,
                Quantity = decimal.Round(request.Quantity, 2),
                Unit = request.Unit.Trim(),
                OriginSnapshot = NormalizeOptional(request.OriginSnapshot) ?? NormalizeOptional(product.Origin) ?? NormalizeOptional(subject.Address) ?? "未填写",
                ProductNameSnapshot = product.Name,
                SpecSnapshot = product.Spec,
                CreatedBy = userId,
                CreatedAt = DateTime.UtcNow,
            };

            await _batchRepository.AddAsync(batch, cancellationToken);

            // 生产主体默认作为批次参与方获得授权
            await _batchRepository.AddParticipantAsync(new BatchParticipant
            {
                BatchId = batch.Id,
                SubjectId = subject.Id,
                RoleInBatch = MapOwnerRole(subject.SubjectType),
                Status = BatchParticipantStatus.Authorized,
                AuthorizedBy = userId,
                AuthorizedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            }, cancellationToken);

            // 批次创建事件写入哈希链
            var payload = HashChainService.BuildBatchPayload(batch, product);
            await _hashChainService.AppendAsync(batch.Id, ChainBusinessType.BatchCreated, batch.Id, payload, userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            await _auditService.SuccessAsync(userId, username, "CREATE_BATCH", "Batch", "Batch", batch.Id.ToString(), $"登记批次 {batch.BatchNo}");
            return batch.Id;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw BusinessException.Conflict("批次号已存在");
        }
        catch (BusinessException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await _auditService.FailAsync(userId, username, "CREATE_BATCH", "Batch", "Product", request.ProductId.ToString(), ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("批次登记失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }
    }

    // 分页查询批次，普通账号只能看到自己主体相关的批次
    public async Task<PagedResult<BatchDto>> ListAsync(BatchQuery query, bool isStaff, long userId, CancellationToken cancellationToken = default)
    {
        long? visibleSubjectId = null;
        if (!isStaff)
        {
            var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
            visibleSubjectId = subject.Id;
        }

        var (items, total) = await _batchRepository.ListAsync(query, visibleSubjectId, cancellationToken);
        return PagedResult<BatchDto>.Create(items, total, query);
    }

    // 查询批次详情，包含参与主体、链摘要、检测报告与召回状态
    public async Task<BatchDetailDto> GetAsync(long batchId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        await EnsureVisibleAsync(batch, userId, isStaff, cancellationToken);

        var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
        var subject = product == null ? null : await _subjectRepository.FindByIdAsync(product.SubjectId, false, cancellationToken);
        var creator = await _userRepository.FindByIdAsync(batch.CreatedBy, false, cancellationToken);
        var counters = await _batchRepository.GetCountersAsync(batch.Id, cancellationToken);
        var participants = await MapParticipantsAsync(batch.Id, cancellationToken);
        var chain = await _hashChainService.GetSummaryAsync(batch.Id, cancellationToken);
        var inspections = await MapInspectionSummariesAsync(batch.Id, cancellationToken);
        var recall = await _recallRepository.FindLatestByBatchAsync(batch.Id, cancellationToken);

        return new BatchDetailDto
        {
            Batch = new BatchDto
            {
                Id = batch.Id,
                BatchNo = batch.BatchNo,
                ProductId = batch.ProductId,
                ProductName = batch.ProductNameSnapshot,
                Spec = batch.SpecSnapshot,
                CategoryName = product == null ? string.Empty : await GetCategoryNameAsync(product.CategoryId, cancellationToken),
                SubjectId = subject?.Id ?? 0,
                SubjectName = subject?.Name ?? string.Empty,
                ProductionDate = batch.ProductionDate,
                ExpiryDate = batch.ExpiryDate,
                Quantity = batch.Quantity,
                Unit = batch.Unit,
                OriginSnapshot = batch.OriginSnapshot,
                CreatedByName = creator?.RealName ?? creator?.Username ?? string.Empty,
                CreatedAt = batch.CreatedAt,
                StageCount = counters.StageCount,
                EvidenceCount = counters.EvidenceCount,
                TraceCodeCount = counters.TraceCodeCount,
                Recalling = counters.Recalling,
                RecalledHistory = counters.RecalledHistory,
            },
            Participants = participants,
            Chain = chain,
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
        };
    }

    // 查询批次参与主体列表
    public async Task<List<ParticipantDto>> ListParticipantsAsync(long batchId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");
        await EnsureVisibleAsync(batch, userId, isStaff, cancellationToken);

        return await MapParticipantsAsync(batchId, cancellationToken);
    }

    // 为批次增加参与主体授权，只有批次归属主体或管理员可以操作
    public async Task<long> AddParticipantAsync(long batchId, long userId, string? username, bool isAdmin, ParticipantAddRequest request, CancellationToken cancellationToken = default)
    {
        // 与提交环节共用批次行锁，授权校验和写入在同一事务内完成
        await using var transaction = await _batchRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            var batch = await _batchRepository.LockRowAsync(batchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            // 进行中的召回需要固定通知对象，禁止此时新增参与方
            var activeRecall = await _recallRepository.FindActiveByBatchAsync(batch.Id, cancellationToken);
            if (activeRecall != null)
            {
                throw BusinessException.Conflict($"该批次存在进行中的召回单 {activeRecall.RecallNo}，暂不能新增参与方");
            }

            // 按主体 Id 升序锁定操作者与目标主体，锁内统一复核资质，避免跨批次互锁
            var subjectIds = new List<long> { request.SubjectId };
            if (!isAdmin)
            {
                var operatorSubject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
                subjectIds.Add(operatorSubject.Id);
            }

            await LockSubjectsAsync(subjectIds, cancellationToken);
            await EnsureOwnedAsync(batch, userId, isAdmin, cancellationToken);

            if (!System.Enum.IsDefined(typeof(BatchParticipantRole), request.RoleInBatch))
            {
                throw new BusinessException("参与角色不合法");
            }

            var target = await _subjectRepository.FindByIdAsync(request.SubjectId, true, cancellationToken)
                ?? throw BusinessException.NotFound("参与主体不存在");

            if (target.AuditStatus != SubjectAuditStatus.Approved)
            {
                throw BusinessException.Conflict("参与主体资质尚未通过审核");
            }

            EnsureRoleMatchesSubjectType(request.RoleInBatch, target.SubjectType);

            var existing = await _batchRepository.FindParticipantAsync(batch.Id, target.Id, request.RoleInBatch, cancellationToken);
            if (existing != null && existing.Status == BatchParticipantStatus.Authorized)
            {
                throw BusinessException.Conflict("该主体已获得相同角色的授权");
            }

            long participantId;
            if (existing != null)
            {
                // 已撤销的记录重新授权，保留原记录便于追溯
                var tracked = await FindTrackedParticipantAsync(batch.Id, target.Id, request.RoleInBatch, cancellationToken);
                tracked!.Status = BatchParticipantStatus.Authorized;
                tracked.AuthorizedBy = userId;
                tracked.AuthorizedAt = DateTime.UtcNow;
                tracked.RevokedAt = null;
                await _batchRepository.UpdateParticipantAsync(tracked, cancellationToken);
                participantId = tracked.Id;

                await transaction.CommitAsync(cancellationToken);
                committed = true;
                await _auditService.SuccessAsync(userId, username, "REAUTHORIZE_PARTICIPANT", "Batch", "Batch", batch.Id.ToString(), $"重新授权 {target.Name}");
                return participantId;
            }

            var participant = new BatchParticipant
            {
                BatchId = batch.Id,
                SubjectId = target.Id,
                RoleInBatch = request.RoleInBatch,
                Status = BatchParticipantStatus.Authorized,
                AuthorizedBy = userId,
                AuthorizedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
            };

            await _batchRepository.AddParticipantAsync(participant, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;
            await _auditService.SuccessAsync(userId, username, "ADD_PARTICIPANT", "Batch", "Batch", batch.Id.ToString(), $"授权 {target.Name} 参与批次");
            return participant.Id;
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 撤销批次参与主体授权
    public async Task RevokeParticipantAsync(long batchId, long participantId, long userId, string? username, bool isAdmin, CancellationToken cancellationToken = default)
    {
        // 与提交环节共用批次行锁，撤销完成后已排队的提交会重新校验授权
        await using var transaction = await _batchRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            var batch = await _batchRepository.LockRowAsync(batchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            if (!isAdmin)
            {
                var operatorSubject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
                    ?? throw BusinessException.Forbidden("当前账号未关联主体档案");
                await LockSubjectsAsync([operatorSubject.Id], cancellationToken);
            }

            await EnsureOwnedAsync(batch, userId, isAdmin, cancellationToken);

            var participants = await _batchRepository.ListParticipantsAsync(batch.Id, cancellationToken);
            var current = participants.FirstOrDefault(item => item.Id == participantId)
                ?? throw BusinessException.NotFound("参与记录不存在");

            if (current.Status == BatchParticipantStatus.Revoked)
            {
                throw BusinessException.Conflict("该授权已被撤销");
            }

            // 批次归属主体自身的授权不允许撤销，避免失去管理入口
            var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
            if (product != null && current.SubjectId == product.SubjectId)
            {
                throw BusinessException.Conflict("不能撤销批次归属主体的授权");
            }

            var tracked = await FindTrackedParticipantAsync(batch.Id, current.SubjectId, current.RoleInBatch, cancellationToken);
            tracked!.Status = BatchParticipantStatus.Revoked;
            tracked.RevokedAt = DateTime.UtcNow;
            await _batchRepository.UpdateParticipantAsync(tracked, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;
            await _auditService.SuccessAsync(userId, username, "REVOKE_PARTICIPANT", "Batch", "Batch", batch.Id.ToString(), $"撤销 {current.SubjectName} 的参与授权");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 判断批次对指定账号是否可见，主体账号只能访问自己生产或参与的批次
    public async Task EnsureVisibleAsync(Batch batch, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        if (isStaff || userId == batch.CreatedBy)
        {
            return;
        }

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken)
            ?? throw BusinessException.Forbidden("无权访问该批次");

        var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
        if (product != null && product.SubjectId == subject.Id)
        {
            return;
        }

        if (await _batchRepository.HasAuthorizedParticipantAsync(batch.Id, subject.Id, cancellationToken))
        {
            return;
        }

        await _auditService.ForbiddenAsync(userId, null, "VIEW_BATCH", "Batch", "Batch", batch.Id.ToString(), "尝试访问无权限的批次");
        throw BusinessException.Forbidden("无权访问该批次");
    }

    // 判断批次是否由当前账号的主体生产，供环节与报告服务复用
    public async Task<bool> IsOwnedByUserAsync(long batchId, long userId, CancellationToken cancellationToken = default)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken);
        if (batch == null)
        {
            return false;
        }

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        if (subject == null)
        {
            return false;
        }

        var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
        return product != null && product.SubjectId == subject.Id;
    }

    // 读取当前账号的批次并校验归属，管理员跳过校验
    private async Task<Batch> GetOwnedBatchAsync(long batchId, long userId, bool isAdmin, CancellationToken cancellationToken)
    {
        var batch = await _batchRepository.FindAsync(batchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        await EnsureOwnedAsync(batch, userId, isAdmin, cancellationToken);
        return batch;
    }

    // 按主体 Id 升序锁定多个主体，避免不同批次交叉授权时形成死锁
    private async Task LockSubjectsAsync(IEnumerable<long> subjectIds, CancellationToken cancellationToken)
    {
        foreach (var subjectId in subjectIds.Distinct().OrderBy(id => id))
        {
            _ = await _subjectRepository.LockByIdAsync(subjectId, cancellationToken)
                ?? throw BusinessException.NotFound("主体不存在");
        }
    }

    // 在已持有批次行锁的情况下校验归属与主体资质
    private async Task EnsureOwnedAsync(Batch batch, long userId, bool isAdmin, CancellationToken cancellationToken)
    {
        if (isAdmin)
        {
            return;
        }

        var subject = await _subjectRepository.FindByUserIdAsync(userId, false, cancellationToken);
        var product = await _productRepository.FindAsync(batch.ProductId, false, cancellationToken);
        if (subject == null || product == null || product.SubjectId != subject.Id)
        {
            await _auditService.ForbiddenAsync(userId, null, "MANAGE_BATCH", "Batch", "Batch", batch.Id.ToString(), "尝试管理非本人主体的批次");
            throw BusinessException.Forbidden("只有批次归属主体可以执行该操作");
        }

        // 主体资质失效后禁止再调整参与方授权
        SubjectGuard.EnsureApproved(subject, "管理批次参与方");
    }

    // 查询参与主体并补齐枚举文字
    private async Task<List<ParticipantDto>> MapParticipantsAsync(long batchId, CancellationToken cancellationToken)
    {
        var participants = await _batchRepository.ListParticipantsAsync(batchId, cancellationToken);
        foreach (var participant in participants)
        {
            participant.SubjectTypeText = EnumText.SubjectType(participant.SubjectType);
            participant.RoleInBatchText = EnumText.BatchParticipantRole(participant.RoleInBatch);
            participant.StatusText = EnumText.BatchParticipantStatus(participant.Status);
        }

        return participants;
    }

    // 查询批次检测报告摘要并补齐机构名称
    private async Task<List<InspectionSummaryDto>> MapInspectionSummariesAsync(long batchId, CancellationToken cancellationToken)
    {
        var reports = await _inspectionRepository.ListByBatchAsync(batchId, cancellationToken);
        var summaries = new List<InspectionSummaryDto>(reports.Count);

        foreach (var report in reports)
        {
            var agency = await _subjectRepository.FindByIdAsync(report.InspectionSubjectId, false, cancellationToken);
            summaries.Add(new InspectionSummaryDto
            {
                Id = report.Id,
                ReportNo = report.ReportNo,
                ReportName = report.ReportName,
                AgencyName = agency?.Name ?? string.Empty,
                InspectedAt = report.InspectedAt,
                Conclusion = report.Conclusion,
                ConclusionText = EnumText.InspectionConclusion(report.Conclusion),
                VerifyStatus = report.VerifyStatus,
                VerifyStatusText = EnumText.ReportVerifyStatus(report.VerifyStatus),
            });
        }

        return summaries;
    }

    // 读取分类名称
    private async Task<string> GetCategoryNameAsync(int categoryId, CancellationToken cancellationToken)
    {
        var category = await _productRepository.FindCategoryAsync(categoryId, false, cancellationToken);
        return category?.Name ?? string.Empty;
    }

    // 取得跟踪状态的参与记录
    private async Task<BatchParticipant?> FindTrackedParticipantAsync(long batchId, long subjectId, BatchParticipantRole role, CancellationToken cancellationToken)
    {
        var participants = await _batchRepository.ListParticipantsAsync(batchId, cancellationToken);
        var target = participants.FirstOrDefault(item => item.SubjectId == subjectId && item.RoleInBatch == role)
            ?? throw BusinessException.NotFound("参与记录不存在");

        return await FindParticipantEntityAsync(target.Id, cancellationToken);
    }

    // 按参与记录 Id 取得跟踪实体
    private async Task<BatchParticipant?> FindParticipantEntityAsync(long participantId, CancellationToken cancellationToken)
    {
        return await _batchRepository.FindParticipantByIdAsync(participantId, true, cancellationToken);
    }

    // 根据主体类型映射批次中的默认角色
    private static BatchParticipantRole MapOwnerRole(SubjectType subjectType)
    {
        return subjectType switch
        {
            SubjectType.Farmer => BatchParticipantRole.Farmer,
            SubjectType.InspectionAgency => BatchParticipantRole.InspectionAgency,
            _ => BatchParticipantRole.Processor,
        };
    }

    // 校验参与角色与主体类型是否匹配
    private static void EnsureRoleMatchesSubjectType(BatchParticipantRole role, SubjectType subjectType)
    {
        var valid = role switch
        {
            BatchParticipantRole.Farmer => subjectType == SubjectType.Farmer,
            BatchParticipantRole.Processor => subjectType == SubjectType.Enterprise,
            BatchParticipantRole.Warehouse => subjectType == SubjectType.Enterprise,
            BatchParticipantRole.Logistics => subjectType == SubjectType.Enterprise,
            BatchParticipantRole.InspectionAgency => subjectType == SubjectType.InspectionAgency,
            BatchParticipantRole.Seller => subjectType == SubjectType.Enterprise,
            _ => false,
        };

        if (!valid)
        {
            throw new BusinessException("参与角色与主体类型不匹配");
        }
    }

    // 校验生产日期与保质期
    private static void ValidateDates(BatchCreateRequest request)
    {
        if (request.ProductionDate is null)
        {
            throw new BusinessException("请选择生产日期");
        }

        var productionDate = request.ProductionDate.Value;
        if (productionDate < new DateOnly(2000, 1, 1))
        {
            throw new BusinessException("生产日期不合理，请选择 2000 年之后的日期");
        }

        if (productionDate > DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)))
        {
            throw new BusinessException("生产日期不能晚于今天");
        }

        if (request.ExpiryDate.HasValue && request.ExpiryDate.Value <= productionDate)
        {
            throw new BusinessException("保质期必须晚于生产日期");
        }

        if (request.ExpiryDate.HasValue && request.ExpiryDate.Value > productionDate.AddYears(10))
        {
            throw new BusinessException("保质期不能超过生产日期后 10 年");
        }
    }

    // 生成批次号，格式为 BN + 日期 + 随机十六进制
    private async Task<string> GenerateBatchNoAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var batchNo = $"BN{DateTime.UtcNow:yyyyMMdd}{HashHelper.CreateRandomHex(3).ToUpperInvariant()}";
            if (!await _batchRepository.BatchNoExistsAsync(batchNo, cancellationToken))
            {
                return batchNo;
            }
        }

        throw new BusinessException("批次号生成失败，请重试", FSSystem.Enum.ResponseCode.InternalError);
    }

    // 可选字段做去空格与空值规范化
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

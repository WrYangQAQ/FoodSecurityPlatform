using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Service;

// 召回服务：召回发起、召回完成、通知下发与通知已读管理
public class RecallService
{
    // 召回仓储
    private readonly RecallRepository _recallRepository;

    // 批次仓储
    private readonly BatchRepository _batchRepository;

    // 用户仓储
    private readonly UserRepository _userRepository;

    // 哈希链服务
    private readonly HashChainService _hashChainService;

    // 批次访问范围校验
    private readonly BatchService _batchService;

    // 审计日志服务
    private readonly AuditService _auditService;

    public RecallService(RecallRepository recallRepository, BatchRepository batchRepository,
        UserRepository userRepository, HashChainService hashChainService,
        BatchService batchService, AuditService auditService)
    {
        _recallRepository = recallRepository;
        _batchRepository = batchRepository;
        _userRepository = userRepository;
        _hashChainService = hashChainService;
        _batchService = batchService;
        _auditService = auditService;
    }

    // 监管人员发起批次召回，同时给参与主体发送站内通知并写入召回存证
    public async Task<long> CreateAsync(long regulatorId, string? regulatorName, RecallCreateRequest request, CancellationToken cancellationToken = default)
    {
        if (!System.Enum.IsDefined(request.Level))
        {
            throw new BusinessException("召回级别不合法");
        }

        Recall recall;
        Batch batch;

        // 持批次锁后再读取参与方并发送通知，避免并发新增参与方漏发通知
        await using var transaction = await _recallRepository.BeginTransactionAsync(cancellationToken);
        try
        {
            batch = await _batchRepository.LockRowAsync(request.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            var active = await _recallRepository.FindActiveByBatchAsync(batch.Id, cancellationToken);
            if (active != null)
            {
                throw BusinessException.Conflict($"该批次已存在进行中的召回单 {active.RecallNo}");
            }

            recall = new Recall
            {
                BatchId = batch.Id,
                RecallNo = $"RC{DateTime.UtcNow:yyyyMMdd}{HashHelper.CreateRandomHex(3).ToUpperInvariant()}",
                Reason = request.Reason.Trim(),
                Level = request.Level,
                Status = RecallStatus.InProgress,
                CreatedBy = regulatorId,
                CreatedAt = DateTime.UtcNow,
            };

            await _recallRepository.AddAsync(recall, cancellationToken);

            if (request.NotifyParticipants)
            {
                await NotifyParticipantsAsync(recall, batch, cancellationToken);
            }

            var payload = HashChainService.BuildRecallPayload(recall);
            await _hashChainService.AppendAsync(batch.Id, ChainBusinessType.RecallCreated, recall.Id, payload, regulatorId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw BusinessException.Conflict("该批次已存在进行中的召回单，请勿重复发起");
        }
        catch (BusinessException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await _auditService.FailAsync(regulatorId, regulatorName, "CREATE_RECALL", "Recall", "Recall", null, ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("召回发起失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }

        await _auditService.SuccessAsync(regulatorId, regulatorName, "CREATE_RECALL", "Recall", "Recall", recall.Id.ToString(),
            $"对批次 {batch.BatchNo} 发起召回：{recall.Reason}");
        return recall.Id;
    }

    // 监管人员完成召回，写入召回完成事件
    public async Task CompleteAsync(long recallId, long regulatorId, string? regulatorName, CancellationToken cancellationToken = default)
    {
        var snapshot = await _recallRepository.FindAsync(recallId, false, cancellationToken)
            ?? throw BusinessException.NotFound("召回单不存在");

        if (snapshot.Status != RecallStatus.InProgress)
        {
            throw BusinessException.Conflict("该召回单已完成，不能重复操作");
        }

        var completedAt = DateTime.UtcNow;

        await using var transaction = await _recallRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 锁批次行后做条件更新，保证并发完成只有一次成功
            _ = await _batchRepository.LockRowAsync(snapshot.BatchId, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");

            var marked = await _recallRepository.TryCompleteAsync(recallId, completedAt, cancellationToken);
            if (!marked)
            {
                throw BusinessException.Conflict("该召回单已被完成，请勿重复操作");
            }

            var recall = await _recallRepository.FindAsync(recallId, false, cancellationToken)
                ?? throw BusinessException.NotFound("召回单不存在");
            var payload = HashChainService.BuildRecallCompletePayload(recall, regulatorId);
            await _hashChainService.AppendAsync(recall.BatchId, ChainBusinessType.RecallCompleted, recall.Id, payload, regulatorId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;
        }
        catch (Exception ex) when (ex is not BusinessException)
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            await _auditService.FailAsync(regulatorId, regulatorName, "COMPLETE_RECALL", "Recall", "Recall", recallId.ToString(), ex.Message, "CHAIN_APPEND_FAILED");
            throw new BusinessException("召回完成操作失败，请稍后重试", FSSystem.Enum.ResponseCode.InternalError);
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }

        await _auditService.SuccessAsync(regulatorId, regulatorName, "COMPLETE_RECALL", "Recall", "Recall", recallId.ToString(), $"召回单 {snapshot.RecallNo} 已完成");
    }

    // 分页查询召回单，仅监管人员与管理员可用
    public async Task<PagedResult<RecallDto>> ListAsync(RecallQuery query, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        if (!isStaff)
        {
            // 非监管用户只能查看自己可见批次的召回记录
            if (query.BatchId == null)
            {
                throw BusinessException.InvalidParameter("请指定要查询的批次");
            }

            var batch = await _batchRepository.FindAsync(query.BatchId.Value, false, cancellationToken)
                ?? throw BusinessException.NotFound("批次不存在");
            await _batchService.EnsureVisibleAsync(batch, userId, false, cancellationToken);
        }

        var (items, total) = await _recallRepository.ListAsync(query, cancellationToken);
        foreach (var item in items)
        {
            FillTexts(item);
        }

        return PagedResult<RecallDto>.Create(items, total, query);
    }

    // 查询召回单详情，批次相关账号可以查看自己批次的召回
    public async Task<RecallDto> GetAsync(long recallId, long userId, bool isStaff, CancellationToken cancellationToken = default)
    {
        var recall = await _recallRepository.FindAsync(recallId, false, cancellationToken)
            ?? throw BusinessException.NotFound("召回单不存在");

        var batch = await _batchRepository.FindAsync(recall.BatchId, false, cancellationToken)
            ?? throw BusinessException.NotFound("批次不存在");

        if (!isStaff)
        {
            await _batchService.EnsureVisibleAsync(batch, userId, false, cancellationToken);
        }

        var creator = await _userRepository.FindByIdAsync(recall.CreatedBy, false, cancellationToken);
        var notifications = await _recallRepository.ListNotificationsAsync(recallId, cancellationToken);
        foreach (var notification in notifications)
        {
            FillTexts(notification);
        }

        var dto = new RecallDto
        {
            Id = recall.Id,
            BatchId = recall.BatchId,
            BatchNo = batch?.BatchNo ?? string.Empty,
            ProductName = batch?.ProductNameSnapshot ?? string.Empty,
            RecallNo = recall.RecallNo,
            Reason = recall.Reason,
            Level = recall.Level,
            LevelText = EnumText.RecallLevel(recall.Level),
            Status = recall.Status,
            StatusText = EnumText.RecallStatus(recall.Status),
            CreatedByName = creator?.RealName ?? creator?.Username ?? string.Empty,
            CreatedAt = recall.CreatedAt,
            CompletedAt = recall.CompletedAt,
            Notifications = notifications,
        };

        return dto;
    }

    // 查询当前用户的站内通知
    public async Task<List<RecallNotificationDto>> ListMyNotificationsAsync(long userId, CancellationToken cancellationToken = default)
    {
        var notifications = await _recallRepository.ListUserNotificationsAsync(userId, cancellationToken);
        foreach (var notification in notifications)
        {
            FillTexts(notification);
            notification.TargetContactMasked = MaskHelper.Phone(notification.TargetContactMasked);
        }

        return notifications;
    }

    // 标记站内通知为已读，只能操作自己的通知
    public async Task MarkNotificationReadAsync(long notificationId, long userId, CancellationToken cancellationToken = default)
    {
        var notification = await _recallRepository.FindNotificationAsync(notificationId, true, cancellationToken)
            ?? throw BusinessException.NotFound("通知不存在");

        if (notification.TargetUserId != userId)
        {
            throw BusinessException.Forbidden("无权操作他人的通知");
        }

        if (notification.ReadAt == null)
        {
            notification.ReadAt = DateTime.UtcNow;
            await _recallRepository.UpdateNotificationAsync(notification, cancellationToken);
        }
    }

    // 给批次参与主体的账号发送站内召回通知
    private async Task NotifyParticipantsAsync(Recall recall, Batch batch, CancellationToken cancellationToken)
    {
        var participants = await _batchRepository.ListParticipantUsersAsync(batch.Id, cancellationToken);
        var content = BuildNotificationContent(recall, batch);
        var now = DateTime.UtcNow;

        foreach (var participant in participants.DistinctBy(item => item.UserId))
        {
            await _recallRepository.AddNotificationAsync(new RecallNotification
            {
                RecallId = recall.Id,
                TargetType = NotificationTargetType.Enterprise,
                TargetUserId = participant.UserId,
                Channel = NotificationChannel.InApp,
                NotifyContent = content,
                NotifyStatus = NotificationStatus.Sent,
                NotifiedAt = now,
            }, cancellationToken);
        }
    }

    // 固定保留批次、召回级别和处置提示，只截短原因部分，避免关键指令被截掉
    private static string BuildNotificationContent(Recall recall, Batch batch)
    {
        const int maxLength = 500;
        var levelText = EnumText.RecallLevel(recall.Level);
        var productName = string.IsNullOrWhiteSpace(batch.ProductNameSnapshot) ? "未知产品" : batch.ProductNameSnapshot;
        var prefix = $"【食品召回通知】批次 {batch.BatchNo}（{productName}）因 ";
        var suffix = $" 发起{levelText}召回，请立即停止销售和使用并配合处理。";
        var available = maxLength - prefix.Length - suffix.Length;

        if (available <= 0)
        {
            // 极端情况下固定部分已超长，退化为不含产品名的模板，仍保留批次、级别与处置要求
            return TruncateForColumn($"【食品召回通知】批次 {batch.BatchNo} 发起{levelText}召回，请立即停止销售和使用并配合处理。", maxLength);
        }

        var reason = recall.Reason.Length <= available
            ? recall.Reason
            : available <= 3
                ? recall.Reason[..available]
                : recall.Reason[..(available - 3)] + "...";

        return prefix + reason + suffix;
    }

    // 按数据库列长度截断文本，预留省略号长度，避免写入超长导致整笔业务回滚
    private static string TruncateForColumn(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return maxLength <= 3 ? value[..maxLength] : value[..(maxLength - 3)] + "...";
    }

    // 补全召回单的枚举文字
    private static void FillTexts(RecallDto dto)
    {
        dto.LevelText = EnumText.RecallLevel(dto.Level);
        dto.StatusText = EnumText.RecallStatus(dto.Status);
    }

    // 补全通知的枚举文字
    private static void FillTexts(RecallNotificationDto dto)
    {
        dto.TargetTypeText = EnumText.NotificationTargetType(dto.TargetType);
        dto.ChannelText = EnumText.NotificationChannel(dto.Channel);
        dto.NotifyStatusText = EnumText.NotificationStatus(dto.NotifyStatus);
    }
}

using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 召回单与召回通知仓储
public class RecallRepository : RepositoryBase
{
    public RecallRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按 Id 查询召回单
    public Task<Recall?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.Recalls.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(recall => recall.Id == id, cancellationToken);
    }

    // 查询批次上进行中的召回单，用于唯一性校验
    public Task<Recall?> FindActiveByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.Recalls.AsNoTracking()
            .FirstOrDefaultAsync(recall => recall.BatchId == batchId && recall.Status == RecallStatus.InProgress, cancellationToken);
    }

    // 查询批次最近一次召回单
    public Task<Recall?> FindLatestByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.Recalls.AsNoTracking()
            .Where(recall => recall.BatchId == batchId)
            .OrderByDescending(recall => recall.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 查询批次下全部召回单
    public Task<List<Recall>> ListByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.Recalls.AsNoTracking()
            .Where(recall => recall.BatchId == batchId)
            .OrderByDescending(recall => recall.Id)
            .ToListAsync(cancellationToken);
    }

    // 新增召回单
    public async Task<Recall> AddAsync(Recall recall, CancellationToken cancellationToken = default)
    {
        Db.Recalls.Add(recall);
        await Db.SaveChangesAsync(cancellationToken);
        return recall;
    }

    // 保存召回单修改
    public async Task UpdateAsync(Recall recall, CancellationToken cancellationToken = default)
    {
        Db.Recalls.Update(recall);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询召回单，带出批次号与产品名称
    public async Task<(List<RecallDto> Items, int Total)> ListAsync(RecallQuery query, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.Recalls.AsNoTracking();

        if (query.BatchId.HasValue)
        {
            source = source.Where(recall => recall.BatchId == query.BatchId.Value);
        }

        if (query.Status.HasValue)
        {
            source = source.Where(recall => recall.Status == query.Status.Value);
        }

        if (query.Level.HasValue)
        {
            source = source.Where(recall => recall.Level == query.Level.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            source = source.Where(recall => recall.RecallNo.Contains(keyword)
                || Db.Batches.Any(batch => batch.Id == recall.BatchId && batch.BatchNo.Contains(keyword)));
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(recall => recall.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(recall => new RecallDto
            {
                Id = recall.Id,
                BatchId = recall.BatchId,
                BatchNo = Db.Batches.Where(batch => batch.Id == recall.BatchId).Select(batch => batch.BatchNo).FirstOrDefault() ?? string.Empty,
                ProductName = Db.Batches.Where(batch => batch.Id == recall.BatchId)
                    .Select(batch => batch.ProductNameSnapshot)
                    .FirstOrDefault() ?? string.Empty,
                RecallNo = recall.RecallNo,
                Reason = recall.Reason,
                Level = recall.Level,
                Status = recall.Status,
                CreatedByName = Db.Users.Where(user => user.Id == recall.CreatedBy).Select(user => user.RealName ?? user.Username).FirstOrDefault() ?? string.Empty,
                CreatedAt = recall.CreatedAt,
                CompletedAt = recall.CompletedAt,
                NotificationCount = Db.RecallNotifications.Count(notification => notification.RecallId == recall.Id),
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    // 仅当召回仍在进行中时置为完成，返回是否由本次调用完成状态变更
    public async Task<bool> TryCompleteAsync(long id, DateTime completedAt, CancellationToken cancellationToken = default)
    {
        var affected = await Db.Recalls
            .Where(recall => recall.Id == id && recall.Status == RecallStatus.InProgress)
            .ExecuteUpdateAsync(setter => setter
                .SetProperty(recall => recall.Status, RecallStatus.Completed)
                .SetProperty(recall => recall.CompletedAt, (DateTime?)completedAt), cancellationToken);

        return affected == 1;
    }

    // 新增召回通知
    public async Task AddNotificationAsync(RecallNotification notification, CancellationToken cancellationToken = default)
    {
        Db.RecallNotifications.Add(notification);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 查询召回单下的通知记录
    public async Task<List<RecallNotificationDto>> ListNotificationsAsync(long recallId, CancellationToken cancellationToken = default)
    {
        return await Db.RecallNotifications.AsNoTracking()
            .Where(notification => notification.RecallId == recallId)
            .OrderBy(notification => notification.Id)
            .Select(notification => new RecallNotificationDto
            {
                Id = notification.Id,
                RecallId = notification.RecallId,
                TargetType = notification.TargetType,
                TargetUserName = notification.TargetUserId == null ? null
                    : Db.Users.Where(user => user.Id == notification.TargetUserId).Select(user => user.Username).FirstOrDefault(),
                TargetContactMasked = notification.TargetContact,
                Channel = notification.Channel,
                NotifyContent = notification.NotifyContent,
                NotifyStatus = notification.NotifyStatus,
                NotifiedAt = notification.NotifiedAt,
                ReadAt = notification.ReadAt,
            })
            .ToListAsync(cancellationToken);
    }

    // 查询指定用户的站内通知，最近通知在前
    public async Task<List<RecallNotificationDto>> ListUserNotificationsAsync(long userId, CancellationToken cancellationToken = default)
    {
        return await Db.RecallNotifications.AsNoTracking()
            .Where(notification => notification.TargetUserId == userId)
            .OrderByDescending(notification => notification.Id)
            .Take(200)
            .Select(notification => new RecallNotificationDto
            {
                Id = notification.Id,
                RecallId = notification.RecallId,
                TargetType = notification.TargetType,
                TargetUserName = null,
                TargetContactMasked = notification.TargetContact,
                Channel = notification.Channel,
                NotifyContent = notification.NotifyContent,
                NotifyStatus = notification.NotifyStatus,
                NotifiedAt = notification.NotifiedAt,
                ReadAt = notification.ReadAt,
            })
            .ToListAsync(cancellationToken);
    }

    // 按 Id 查询通知记录
    public Task<RecallNotification?> FindNotificationAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.RecallNotifications.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(notification => notification.Id == id, cancellationToken);
    }

    // 保存通知状态变更
    public async Task UpdateNotificationAsync(RecallNotification notification, CancellationToken cancellationToken = default)
    {
        Db.RecallNotifications.Update(notification);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 统计进行中的召回数量
    public Task<int> CountActiveAsync(CancellationToken cancellationToken = default)
    {
        return Db.Recalls.AsNoTracking().CountAsync(recall => recall.Status == RecallStatus.InProgress, cancellationToken);
    }
}

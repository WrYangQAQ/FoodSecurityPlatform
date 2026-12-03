using FSSystem.Config;
using FSSystem.Entity;
using FSSystem.Enums;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 环节记录与附件仓储
public class StageRecordRepository : RepositoryBase
{
    public StageRecordRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按 Id 查询环节记录
    public Task<StageRecord?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.StageRecords.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(record => record.Id == id, cancellationToken);
    }

    // 查询批次下的全部环节记录，按环节类型与发生时间排序
    public Task<List<StageRecord>> ListByBatchAsync(long batchId, bool includeDraft = false, CancellationToken cancellationToken = default)
    {
        var source = Db.StageRecords.AsNoTracking().Where(record => record.BatchId == batchId);
        if (!includeDraft)
        {
            source = source.Where(record => record.Status == StageRecordStatus.Recorded);
        }

        return source.OrderBy(record => record.StageType).ThenBy(record => record.RecordTime).ThenBy(record => record.Id)
            .ToListAsync(cancellationToken);
    }

    // 查询批次下某主体的环节记录，用于越权校验
    public Task<bool> AnyBySubjectAsync(long batchId, long subjectId, CancellationToken cancellationToken = default)
    {
        return Db.StageRecords.AsNoTracking().AnyAsync(record => record.BatchId == batchId && record.OperatorSubjectId == subjectId, cancellationToken);
    }

    // 新增环节记录
    public async Task<StageRecord> AddAsync(StageRecord record, CancellationToken cancellationToken = default)
    {
        Db.StageRecords.Add(record);
        await Db.SaveChangesAsync(cancellationToken);
        return record;
    }

    // 仅当记录仍是草稿且属于当前录入人时置为已确认，返回是否由本次调用完成状态变更
    public async Task<bool> TryMarkRecordedAsync(long id, long operatorUserId, CancellationToken cancellationToken = default)
    {
        var affected = await Db.StageRecords
            .Where(record => record.Id == id && record.OperatorUserId == operatorUserId && record.Status == StageRecordStatus.Draft)
            .ExecuteUpdateAsync(setter => setter.SetProperty(record => record.Status, StageRecordStatus.Recorded), cancellationToken);

        return affected == 1;
    }

    // 保存环节记录修改
    public async Task UpdateAsync(StageRecord record, CancellationToken cancellationToken = default)
    {
        Db.StageRecords.Update(record);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 批量查询多个环节记录的附件
    public async Task<Dictionary<long, List<StageAttachment>>> ListAttachmentsByStagesAsync(IReadOnlyCollection<long> stageIds, CancellationToken cancellationToken = default)
    {
        if (stageIds.Count == 0)
        {
            return new Dictionary<long, List<StageAttachment>>();
        }

        var attachments = await Db.StageAttachments.AsNoTracking()
            .Where(item => stageIds.Contains(item.StageRecordId))
            .OrderBy(item => item.StoredFileName)
            .ToListAsync(cancellationToken);

        return attachments.GroupBy(item => item.StageRecordId).ToDictionary(group => group.Key, group => group.ToList());
    }

    // 按 Id 查询附件
    public Task<StageAttachment?> FindAttachmentAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.StageAttachments.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    // 统计指定环节记录的附件数量
    public Task<int> CountAttachmentsAsync(long stageRecordId, CancellationToken cancellationToken = default)
    {
        return Db.StageAttachments.AsNoTracking().CountAsync(item => item.StageRecordId == stageRecordId, cancellationToken);
    }

    // 新增环节附件
    public async Task AddAttachmentAsync(StageAttachment attachment, CancellationToken cancellationToken = default)
    {
        Db.StageAttachments.Add(attachment);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 删除环节附件
    public async Task RemoveAttachmentAsync(StageAttachment attachment, CancellationToken cancellationToken = default)
    {
        Db.StageAttachments.Remove(attachment);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 删除没有存证的草稿，调用方必须已持有批次行锁；删除条件同时限定草稿状态与无存证
    public async Task<bool> DeleteDraftIfNoEvidenceAsync(long id, CancellationToken cancellationToken = default)
    {
        var record = await Db.StageRecords.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (record == null || record.Status != StageRecordStatus.Draft)
        {
            return false;
        }

        var deleted = await Db.StageRecords
            .Where(item => item.Id == id && item.Status == StageRecordStatus.Draft)
            .Where(item => !Db.HashChainRecords.Any(chain =>
                chain.BizType == ChainBusinessType.StageRecord && chain.BizId == item.Id))
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0;
    }

    // 统计已存证的环节记录数量
    public Task<int> CountRecordedAsync(CancellationToken cancellationToken = default)
    {
        return Db.StageRecords.AsNoTracking().CountAsync(record => record.Status == StageRecordStatus.Recorded, cancellationToken);
    }
}

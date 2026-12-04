using FSSystem.Config;
using FSSystem.Entity;
using FSSystem.Enums;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 哈希链存证仓储
public class HashChainRepository : RepositoryBase
{
    public HashChainRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 查询批次下的全部存证，按链序号升序
    public Task<List<HashChainRecord>> ListByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking()
            .Where(record => record.BatchId == batchId)
            .OrderBy(record => record.SeqNo)
            .ToListAsync(cancellationToken);
    }

    // 查询批次链尾存证
    public Task<HashChainRecord?> FindLastAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking()
            .Where(record => record.BatchId == batchId)
            .OrderByDescending(record => record.SeqNo)
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 按存证编号查询存证
    public Task<HashChainRecord?> FindByEvidenceNoAsync(string evidenceNo, CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking().FirstOrDefaultAsync(record => record.EvidenceNo == evidenceNo, cancellationToken);
    }

    // 查询某业务记录对应的存证
    public Task<HashChainRecord?> FindByBizAsync(long batchId, ChainBusinessType bizType, long bizId, CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking()
            .OrderByDescending(record => record.SeqNo)
            .FirstOrDefaultAsync(record => record.BatchId == batchId && record.BizType == bizType && record.BizId == bizId, cancellationToken);
    }

    // 查询批次下一类业务事件的存证集合
    public Task<List<HashChainRecord>> ListByBizTypeAsync(long batchId, ChainBusinessType bizType, CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking()
            .Where(record => record.BatchId == batchId && record.BizType == bizType)
            .OrderBy(record => record.SeqNo)
            .ToListAsync(cancellationToken);
    }

    // 新增存证记录
    public async Task AddAsync(HashChainRecord record, CancellationToken cancellationToken = default)
    {
        Db.HashChainRecords.Add(record);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 统计存证总数
    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return Db.HashChainRecords.AsNoTracking().CountAsync(cancellationToken);
    }
}

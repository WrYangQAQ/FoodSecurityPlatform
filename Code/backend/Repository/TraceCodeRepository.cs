using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 溯源码与扫码查询记录仓储
public class TraceCodeRepository : RepositoryBase
{
    public TraceCodeRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按溯源码查询
    public Task<TraceCode?> FindByCodeAsync(string code, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.TraceCodes.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(item => item.Code == code, cancellationToken);
    }

    // 判断溯源码是否已被占用
    public Task<bool> CodeExistsAsync(string code, CancellationToken cancellationToken = default)
    {
        return Db.TraceCodes.AsNoTracking().AnyAsync(item => item.Code == code, cancellationToken);
    }

    // 查询批次下的全部溯源码
    public Task<List<TraceCode>> ListByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.TraceCodes.AsNoTracking()
            .Where(item => item.BatchId == batchId)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    // 统计批次已生成的溯源码数量
    public Task<int> CountByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.TraceCodes.AsNoTracking().CountAsync(item => item.BatchId == batchId, cancellationToken);
    }

    // 批量写入溯源码
    public async Task AddRangeAsync(IReadOnlyCollection<TraceCode> codes, CancellationToken cancellationToken = default)
    {
        Db.TraceCodes.AddRange(codes);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 写入扫码查询记录
    public async Task AddQueryRecordAsync(QueryRecord record, CancellationToken cancellationToken = default)
    {
        Db.QueryRecords.Add(record);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询扫码记录
    public async Task<(List<QueryRecordDto> Items, int Total)> ListQueryRecordsAsync(QueryRecordQuery query, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.QueryRecords.AsNoTracking();

        if (query.VerifyResult.HasValue)
        {
            source = source.Where(record => record.VerifyResult == query.VerifyResult.Value);
        }

        if (query.BatchId.HasValue)
        {
            source = source.Where(record => record.BatchId == query.BatchId.Value);
        }

        if (query.StartTime.HasValue)
        {
            source = source.Where(record => record.QueryTime >= query.StartTime.Value);
        }

        if (query.EndTime.HasValue)
        {
            source = source.Where(record => record.QueryTime <= query.EndTime.Value);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(record => record.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(record => new QueryRecordDto
            {
                Id = record.Id,
                InputCodeMasked = record.InputCodeMasked,
                BatchId = record.BatchId,
                VerifyResult = record.VerifyResult,
                QueryIp = record.QueryIp,
                QueryTime = record.QueryTime,
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    // 统计扫码查询总次数
    public Task<int> CountQueriesAsync(CancellationToken cancellationToken = default)
    {
        return Db.QueryRecords.AsNoTracking().CountAsync(cancellationToken);
    }
}

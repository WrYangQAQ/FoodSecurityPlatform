using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 审计日志仓储
public class AuditRepository : RepositoryBase
{
    public AuditRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 写入一条审计日志
    public async Task AddAsync(AuditLog log, CancellationToken cancellationToken = default)
    {
        Db.AuditLogs.Add(log);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询审计日志
    public async Task<(List<AuditLogDto> Items, int Total)> ListAsync(AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            source = source.Where(log => log.Action == query.Action);
        }

        if (!string.IsNullOrWhiteSpace(query.Module))
        {
            source = source.Where(log => log.Module == query.Module);
        }

        if (query.Result.HasValue)
        {
            source = source.Where(log => log.Result == query.Result.Value);
        }

        if (query.UserId.HasValue)
        {
            source = source.Where(log => log.UserId == query.UserId.Value);
        }

        if (query.StartTime.HasValue)
        {
            source = source.Where(log => log.CreatedAt >= query.StartTime.Value);
        }

        if (query.EndTime.HasValue)
        {
            source = source.Where(log => log.CreatedAt <= query.EndTime.Value);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(log => log.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(log => new AuditLogDto
            {
                Id = log.Id,
                UserId = log.UserId,
                Username = log.Username,
                Action = log.Action,
                Module = log.Module,
                TargetType = log.TargetType,
                TargetId = log.TargetId,
                Result = log.Result,
                ErrorCode = log.ErrorCode,
                Detail = log.Detail,
                Ip = log.Ip,
                UserAgent = log.UserAgent,
                CreatedAt = log.CreatedAt,
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }
}

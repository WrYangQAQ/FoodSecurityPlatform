using System.Data;
using FSSystem.Config;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 备份数据导出仓储：在同一可串行化事务内导出全量数据，保证各表来自同一时点
public class BackupDataRepository : RepositoryBase
{
    public BackupDataRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 导出全部业务表数据与记录数量，键为表名，值为记录集合
    public async Task<Dictionary<string, object?>> ExportAllAsync(CancellationToken cancellationToken = default)
    {
        // 可串行化事务让导出期间的其他提交等待，避免出现跨表不一致的快照
        await using var transaction = await Db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var data = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["ExportedAt"] = DateTime.UtcNow,
                ["Counts"] = new Dictionary<string, int>(StringComparer.Ordinal)
                {
                    ["Users"] = await Db.Users.AsNoTracking().CountAsync(cancellationToken),
                    ["Subjects"] = await Db.Subjects.AsNoTracking().CountAsync(cancellationToken),
                    ["Products"] = await Db.Products.AsNoTracking().CountAsync(cancellationToken),
                    ["Batches"] = await Db.Batches.AsNoTracking().CountAsync(cancellationToken),
                    ["StageRecords"] = await Db.StageRecords.AsNoTracking().CountAsync(cancellationToken),
                    ["HashChainRecords"] = await Db.HashChainRecords.AsNoTracking().CountAsync(cancellationToken),
                    ["TraceCodes"] = await Db.TraceCodes.AsNoTracking().CountAsync(cancellationToken),
                    ["InspectionReports"] = await Db.InspectionReports.AsNoTracking().CountAsync(cancellationToken),
                    ["Recalls"] = await Db.Recalls.AsNoTracking().CountAsync(cancellationToken),
                    ["AuditLogs"] = await Db.AuditLogs.AsNoTracking().CountAsync(cancellationToken),
                },
                ["Roles"] = await Db.Roles.AsNoTracking().ToListAsync(cancellationToken),
                ["Users"] = await Db.Users.AsNoTracking().ToListAsync(cancellationToken),
                ["UserRoles"] = await Db.UserRoles.AsNoTracking().ToListAsync(cancellationToken),
                ["Subjects"] = await Db.Subjects.AsNoTracking().ToListAsync(cancellationToken),
                ["SubjectQualifications"] = await Db.SubjectQualifications.AsNoTracking().ToListAsync(cancellationToken),
                ["ProductCategories"] = await Db.ProductCategories.AsNoTracking().ToListAsync(cancellationToken),
                ["Products"] = await Db.Products.AsNoTracking().ToListAsync(cancellationToken),
                ["Batches"] = await Db.Batches.AsNoTracking().ToListAsync(cancellationToken),
                ["BatchParticipants"] = await Db.BatchParticipants.AsNoTracking().ToListAsync(cancellationToken),
                ["StageRecords"] = await Db.StageRecords.AsNoTracking().ToListAsync(cancellationToken),
                ["StageAttachments"] = await Db.StageAttachments.AsNoTracking().ToListAsync(cancellationToken),
                ["HashChainRecords"] = await Db.HashChainRecords.AsNoTracking().ToListAsync(cancellationToken),
                ["TraceCodes"] = await Db.TraceCodes.AsNoTracking().ToListAsync(cancellationToken),
                ["QueryRecords"] = await Db.QueryRecords.AsNoTracking().ToListAsync(cancellationToken),
                ["InspectionReports"] = await Db.InspectionReports.AsNoTracking().ToListAsync(cancellationToken),
                ["Recalls"] = await Db.Recalls.AsNoTracking().ToListAsync(cancellationToken),
                ["RecallNotifications"] = await Db.RecallNotifications.AsNoTracking().ToListAsync(cancellationToken),
                ["AuditLogs"] = await Db.AuditLogs.AsNoTracking().ToListAsync(cancellationToken),
                ["BackupRecords"] = await Db.BackupRecords.AsNoTracking().ToListAsync(cancellationToken),
            };

            await transaction.CommitAsync(cancellationToken);
            return data;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

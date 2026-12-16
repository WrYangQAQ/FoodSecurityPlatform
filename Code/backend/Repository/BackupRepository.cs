using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 备份记录仓储
public class BackupRepository : RepositoryBase
{
    public BackupRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 新增备份记录
    public async Task<BackupRecord> AddAsync(BackupRecord record, CancellationToken cancellationToken = default)
    {
        Db.BackupRecords.Add(record);
        await Db.SaveChangesAsync(cancellationToken);
        return record;
    }

    // 保存备份记录修改
    public async Task UpdateAsync(BackupRecord record, CancellationToken cancellationToken = default)
    {
        Db.BackupRecords.Update(record);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 按 Id 查询备份记录
    public Task<BackupRecord?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.BackupRecords.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(record => record.Id == id, cancellationToken);
    }

    // 查询最近的备份记录
    public async Task<List<BackupDto>> ListAsync(int take, CancellationToken cancellationToken = default)
    {
        return await Db.BackupRecords.AsNoTracking()
            .OrderByDescending(record => record.Id)
            .Take(take)
            .Select(record => new BackupDto
            {
                Id = record.Id,
                BackupName = record.BackupName,
                BackupType = record.BackupType,
                FileSize = record.FileSize,
                Checksum = record.Checksum,
                Success = record.Success,
                ErrorMessage = record.ErrorMessage,
                RestoreVerified = record.RestoreVerified,
                RestoreVerifiedAt = record.RestoreVerifiedAt,
                IntegrityVerified = record.IntegrityVerified,
                IntegrityVerifiedAt = record.IntegrityVerifiedAt,
                CreatedByName = Db.Users.Where(user => user.Id == record.CreatedBy).Select(user => user.Username).FirstOrDefault() ?? string.Empty,
                CreatedAt = record.CreatedAt,
            })
            .ToListAsync(cancellationToken);
    }
}

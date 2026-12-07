using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 主体档案与资质附件仓储
public class SubjectRepository : RepositoryBase
{
    public SubjectRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按关联账号查询主体
    public Task<Subject?> FindByUserIdAsync(long userId, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.Subjects.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(subject => subject.UserId == userId, cancellationToken);
    }

    // 按主体 Id 查询主体
    public Task<Subject?> FindByIdAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.Subjects.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(subject => subject.Id == id, cancellationToken);
    }

    // 在事务内按用户 Id 锁定主体行，串行化资料修改、资质变更与审核
    public Task<Subject?> LockByUserIdAsync(long userId, CancellationToken cancellationToken = default)
    {
        return Db.Subjects
            .FromSqlInterpolated($"SELECT * FROM [Subjects] WITH (UPDLOCK, HOLDLOCK) WHERE [UserId] = {userId}")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 在事务内按主体 Id 锁定主体行
    public Task<Subject?> LockByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        return Db.Subjects
            .FromSqlInterpolated($"SELECT * FROM [Subjects] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {id}")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 批量查询主体名称，供公开溯源在同一快照内补齐展示名称
    public async Task<Dictionary<long, string>> ListNamesAsync(IReadOnlyCollection<long> subjectIds, CancellationToken cancellationToken = default)
    {
        if (subjectIds.Count == 0)
        {
            return new Dictionary<long, string>();
        }

        return await Db.Subjects.AsNoTracking()
            .Where(subject => subjectIds.Contains(subject.Id))
            .Select(subject => new { subject.Id, subject.Name })
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    // 新增主体并保存
    public async Task<Subject> AddAsync(Subject subject, CancellationToken cancellationToken = default)
    {
        Db.Subjects.Add(subject);
        await Db.SaveChangesAsync(cancellationToken);
        return subject;
    }

    // 分页查询主体列表并带出关联账号名称
    public async Task<(List<Subject> Subjects, Dictionary<long, string> Usernames, int Total)> ListAsync(SubjectQuery query, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.Subjects.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            source = source.Where(subject => subject.Name.Contains(keyword) || (subject.LicenseNo != null && subject.LicenseNo.Contains(keyword)));
        }

        if (query.SubjectType.HasValue)
        {
            source = source.Where(subject => subject.SubjectType == query.SubjectType.Value);
        }

        if (query.AuditStatus.HasValue)
        {
            source = source.Where(subject => subject.AuditStatus == query.AuditStatus.Value);
        }

        var total = await source.CountAsync(cancellationToken);
        var subjects = await source.OrderByDescending(subject => subject.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync(cancellationToken);

        var userIds = subjects.Select(subject => subject.UserId).ToArray();
        var usernames = await Db.Users.AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Username })
            .ToDictionaryAsync(item => item.Id, item => item.Username, cancellationToken);

        return (subjects, usernames, total);
    }

    // 查询主体的资质附件列表
    public Task<List<SubjectQualification>> ListQualificationsAsync(long subjectId, CancellationToken cancellationToken = default)
    {
        return Db.SubjectQualifications.AsNoTracking()
            .Where(item => item.SubjectId == subjectId)
            .OrderByDescending(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    // 按附件 Id 查询资质附件
    public Task<SubjectQualification?> FindQualificationAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.SubjectQualifications.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    // 新增资质附件
    public async Task AddQualificationAsync(SubjectQualification qualification, CancellationToken cancellationToken = default)
    {
        Db.SubjectQualifications.Add(qualification);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 删除资质附件
    public async Task RemoveQualificationAsync(SubjectQualification qualification, CancellationToken cancellationToken = default)
    {
        Db.SubjectQualifications.Remove(qualification);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 统计指定审核状态的主体数量
    public Task<int> CountByAuditStatusAsync(FSSystem.Enums.SubjectAuditStatus status, CancellationToken cancellationToken = default)
    {
        return Db.Subjects.AsNoTracking().CountAsync(subject => subject.AuditStatus == status, cancellationToken);
    }

    // 按主体类型统计数量
    public Task<int> CountByTypeAsync(FSSystem.Enums.SubjectType type, CancellationToken cancellationToken = default)
    {
        return Db.Subjects.AsNoTracking().CountAsync(subject => subject.SubjectType == type, cancellationToken);
    }
}

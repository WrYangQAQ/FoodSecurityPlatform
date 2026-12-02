using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enums;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 批次与批次参与主体仓储
public class BatchRepository : RepositoryBase
{
    public BatchRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按 Id 查询批次
    public Task<Batch?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.Batches.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(batch => batch.Id == id, cancellationToken);
    }

    // 按批次号判断是否已存在
    public Task<bool> BatchNoExistsAsync(string batchNo, CancellationToken cancellationToken = default)
    {
        return Db.Batches.AsNoTracking().AnyAsync(batch => batch.BatchNo == batchNo, cancellationToken);
    }

    // 新增批次
    public async Task<Batch> AddAsync(Batch batch, CancellationToken cancellationToken = default)
    {
        Db.Batches.Add(batch);
        await Db.SaveChangesAsync(cancellationToken);
        return batch;
    }

    // 在事务内对批次行加更新锁，保证同一批次的存证串行追加
    public Task<Batch?> LockRowAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.Batches
            .FromSqlInterpolated($"SELECT * FROM [Batches] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {batchId}")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);
    }

    // 查询批次参与主体，带出主体名称与类型
    public Task<List<ParticipantDto>> ListParticipantsAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.BatchParticipants.AsNoTracking()
            .Where(participant => participant.BatchId == batchId)
            .Join(Db.Subjects.AsNoTracking(), participant => participant.SubjectId, subject => subject.Id, (participant, subject) => new ParticipantDto
            {
                Id = participant.Id,
                SubjectId = participant.SubjectId,
                SubjectName = subject.Name,
                SubjectType = subject.SubjectType,
                RoleInBatch = participant.RoleInBatch,
                Status = participant.Status,
                AuthorizedAt = participant.AuthorizedAt,
                RevokedAt = participant.RevokedAt,
            })
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    // 查询批次中某主体的有效参与授权
    public Task<BatchParticipant?> FindParticipantAsync(long batchId, long subjectId, CancellationToken cancellationToken = default)
    {
        return Db.BatchParticipants.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BatchId == batchId && item.SubjectId == subjectId, cancellationToken);
    }

    // 判断主体是否已在批次中获得授权
    public Task<bool> HasAuthorizedParticipantAsync(long batchId, long subjectId, CancellationToken cancellationToken = default)
    {
        return Db.BatchParticipants.AsNoTracking()
            .AnyAsync(item => item.BatchId == batchId && item.SubjectId == subjectId && item.Status == BatchParticipantStatus.Authorized, cancellationToken);
    }

    // 按主体与角色查询参与记录
    public Task<BatchParticipant?> FindParticipantAsync(long batchId, long subjectId, BatchParticipantRole role, CancellationToken cancellationToken = default)
    {
        return Db.BatchParticipants.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BatchId == batchId && item.SubjectId == subjectId && item.RoleInBatch == role, cancellationToken);
    }

    // 按参与记录 Id 查询，可选择跟踪变更
    public Task<BatchParticipant?> FindParticipantByIdAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.BatchParticipants.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    // 新增参与主体授权记录
    public async Task AddParticipantAsync(BatchParticipant participant, CancellationToken cancellationToken = default)
    {
        Db.BatchParticipants.Add(participant);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 保存参与主体授权状态变更
    public async Task UpdateParticipantAsync(BatchParticipant participant, CancellationToken cancellationToken = default)
    {
        Db.BatchParticipants.Update(participant);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询批次列表，支持主体可见范围过滤
    public async Task<(List<BatchDto> Items, int Total)> ListAsync(BatchQuery query, long? visibleSubjectId, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.Batches.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            source = source.Where(batch => batch.BatchNo.Contains(keyword) || batch.ProductNameSnapshot.Contains(keyword));
        }

        if (query.ProductId.HasValue)
        {
            source = source.Where(batch => batch.ProductId == query.ProductId.Value);
        }

        if (query.SubjectId.HasValue)
        {
            source = source.Where(batch => Db.Products.Any(product => product.Id == batch.ProductId && product.SubjectId == query.SubjectId.Value));
        }

        if (query.Recalling.HasValue)
        {
            source = query.Recalling.Value
                ? source.Where(batch => Db.Recalls.Any(recall => recall.BatchId == batch.Id && recall.Status == RecallStatus.InProgress))
                : source.Where(batch => !Db.Recalls.Any(recall => recall.BatchId == batch.Id && recall.Status == RecallStatus.InProgress));
        }

        // 非监管人员只能看到自己主体生产或参与授权的批次
        if (visibleSubjectId.HasValue)
        {
            var subjectId = visibleSubjectId.Value;
            source = source.Where(batch => Db.Products.Any(product => product.Id == batch.ProductId && product.SubjectId == subjectId)
                || Db.BatchParticipants.Any(participant => participant.BatchId == batch.Id && participant.SubjectId == subjectId && participant.Status == BatchParticipantStatus.Authorized));
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(batch => batch.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(batch => new BatchDto
            {
                Id = batch.Id,
                BatchNo = batch.BatchNo,
                ProductId = batch.ProductId,
                ProductName = batch.ProductNameSnapshot,
                Spec = batch.SpecSnapshot,
                CategoryName = Db.Products.Where(product => product.Id == batch.ProductId)
                    .Join(Db.ProductCategories, product => product.CategoryId, category => category.Id, (product, category) => category.Name)
                    .FirstOrDefault() ?? string.Empty,
                SubjectId = Db.Products.Where(product => product.Id == batch.ProductId).Select(product => product.SubjectId).FirstOrDefault(),
                SubjectName = Db.Products.Where(product => product.Id == batch.ProductId)
                    .Join(Db.Subjects, product => product.SubjectId, subject => subject.Id, (product, subject) => subject.Name)
                    .FirstOrDefault() ?? string.Empty,
                ProductionDate = batch.ProductionDate,
                ExpiryDate = batch.ExpiryDate,
                Quantity = batch.Quantity,
                Unit = batch.Unit,
                OriginSnapshot = batch.OriginSnapshot,
                CreatedByName = Db.Users.Where(user => user.Id == batch.CreatedBy).Select(user => user.RealName ?? user.Username).FirstOrDefault() ?? string.Empty,
                CreatedAt = batch.CreatedAt,
                StageCount = Db.StageRecords.Count(stage => stage.BatchId == batch.Id && stage.Status == StageRecordStatus.Recorded),
                EvidenceCount = Db.HashChainRecords.Count(record => record.BatchId == batch.Id),
                TraceCodeCount = Db.TraceCodes.Count(code => code.BatchId == batch.Id),
                Recalling = Db.Recalls.Any(recall => recall.BatchId == batch.Id && recall.Status == RecallStatus.InProgress),
                RecalledHistory = Db.Recalls.Any(recall => recall.BatchId == batch.Id && recall.Status == RecallStatus.Completed),
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    // 查询批次上的统计数字，用于详情页汇总
    public async Task<(int StageCount, int EvidenceCount, int TraceCodeCount, bool Recalling, bool RecalledHistory)> GetCountersAsync(long batchId, CancellationToken cancellationToken = default)
    {
        var stageCount = await Db.StageRecords.AsNoTracking().CountAsync(stage => stage.BatchId == batchId && stage.Status == StageRecordStatus.Recorded, cancellationToken);
        var evidenceCount = await Db.HashChainRecords.AsNoTracking().CountAsync(record => record.BatchId == batchId, cancellationToken);
        var traceCodeCount = await Db.TraceCodes.AsNoTracking().CountAsync(code => code.BatchId == batchId, cancellationToken);
        var recalling = await Db.Recalls.AsNoTracking().AnyAsync(recall => recall.BatchId == batchId && recall.Status == RecallStatus.InProgress, cancellationToken);
        var recalledHistory = await Db.Recalls.AsNoTracking().AnyAsync(recall => recall.BatchId == batchId && recall.Status == RecallStatus.Completed, cancellationToken);
        return (stageCount, evidenceCount, traceCodeCount, recalling, recalledHistory);
    }

    // 查询批次参与主体对应的账号，用于召回通知
    public async Task<List<(long UserId, string Username, string SubjectName)>> ListParticipantUsersAsync(long batchId, CancellationToken cancellationToken = default)
    {
        var rows = await Db.BatchParticipants.AsNoTracking()
            .Where(participant => participant.BatchId == batchId && participant.Status == BatchParticipantStatus.Authorized)
            .Join(Db.Subjects.AsNoTracking(), participant => participant.SubjectId, subject => subject.Id,
                (participant, subject) => new { subject.UserId, subject.Name })
            .Join(Db.Users.AsNoTracking(), item => item.UserId, user => user.Id,
                (item, user) => new { user.Id, user.Username, item.Name })
            .Distinct()
            .ToListAsync(cancellationToken);

        return rows.Select(row => (row.Id, row.Username, row.Name)).ToList();
    }

    // 统计批次数
    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return Db.Batches.AsNoTracking().CountAsync(cancellationToken);
    }
}

using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository;

// 检测报告仓储
public class InspectionRepository : RepositoryBase
{
    public InspectionRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

    // 按 Id 查询检测报告
    public Task<InspectionReport?> FindAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
    {
        var query = Db.InspectionReports.AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.FirstOrDefaultAsync(report => report.Id == id, cancellationToken);
    }

    // 仅当报告仍待核验时写入核验结果，返回是否由本次调用完成核验
    public async Task<bool> TryMarkVerifiedAsync(long id, FSSystem.Enums.ReportVerifyStatus status, string? remark,
        long verifiedBy, DateTime verifiedAt, CancellationToken cancellationToken = default)
    {
        var affected = await Db.InspectionReports
            .Where(report => report.Id == id && report.VerifyStatus == FSSystem.Enums.ReportVerifyStatus.Pending)
            .ExecuteUpdateAsync(setter => setter
                .SetProperty(report => report.VerifyStatus, status)
                .SetProperty(report => report.VerifyRemark, remark)
                .SetProperty(report => report.VerifiedBy, (long?)verifiedBy)
                .SetProperty(report => report.VerifiedAt, (DateTime?)verifiedAt), cancellationToken);

        return affected == 1;
    }

    // 按报告编号判断是否已存在
    public Task<bool> ReportNoExistsAsync(string reportNo, CancellationToken cancellationToken = default)
    {
        return Db.InspectionReports.AsNoTracking().AnyAsync(report => report.ReportNo == reportNo, cancellationToken);
    }

    // 新增检测报告
    public async Task<InspectionReport> AddAsync(InspectionReport report, CancellationToken cancellationToken = default)
    {
        Db.InspectionReports.Add(report);
        await Db.SaveChangesAsync(cancellationToken);
        return report;
    }

    // 保存检测报告修改
    public async Task UpdateAsync(InspectionReport report, CancellationToken cancellationToken = default)
    {
        Db.InspectionReports.Update(report);
        await Db.SaveChangesAsync(cancellationToken);
    }

    // 分页查询检测报告，带出批次、产品、机构与人员名称
    public async Task<(List<InspectionReportDto> Items, int Total)> ListAsync(InspectionQuery query, long? agencySubjectId, CancellationToken cancellationToken = default)
    {
        query.Normalize();
        var source = Db.InspectionReports.AsNoTracking();

        if (query.BatchId.HasValue)
        {
            source = source.Where(report => report.BatchId == query.BatchId.Value);
        }

        if (query.InspectionSubjectId.HasValue)
        {
            source = source.Where(report => report.InspectionSubjectId == query.InspectionSubjectId.Value);
        }

        if (query.VerifyStatus.HasValue)
        {
            source = source.Where(report => report.VerifyStatus == query.VerifyStatus.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
        {
            var keyword = query.Keyword.Trim();
            source = source.Where(report => report.ReportNo.Contains(keyword) || report.ReportName.Contains(keyword));
        }

        // 检测机构账号只能查看自己出具的报告
        if (agencySubjectId.HasValue)
        {
            source = source.Where(report => report.InspectionSubjectId == agencySubjectId.Value);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source.OrderByDescending(report => report.Id)
            .Skip((query.PageIndex - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(report => new InspectionReportDto
            {
                Id = report.Id,
                BatchId = report.BatchId,
                BatchNo = Db.Batches.Where(batch => batch.Id == report.BatchId).Select(batch => batch.BatchNo).FirstOrDefault() ?? string.Empty,
                ProductName = Db.Batches.Where(batch => batch.Id == report.BatchId)
                    .Select(batch => batch.ProductNameSnapshot)
                    .FirstOrDefault() ?? string.Empty,
                ReportNo = report.ReportNo,
                ReportName = report.ReportName,
                InspectionSubjectId = report.InspectionSubjectId,
                AgencyName = Db.Subjects.Where(subject => subject.Id == report.InspectionSubjectId).Select(subject => subject.Name).FirstOrDefault() ?? string.Empty,
                InspectedAt = report.InspectedAt,
                Conclusion = report.Conclusion,
                ItemsJson = report.ItemsJson,
                OriginalFileName = report.OriginalFileName,
                FileType = report.FileType,
                FileSize = report.FileSize,
                FileHashShort = report.FileHash.Substring(0, 12),
                UploadedByName = Db.Users.Where(user => user.Id == report.UploadedBy).Select(user => user.RealName ?? user.Username).FirstOrDefault() ?? string.Empty,
                UploadedAt = report.UploadedAt,
                VerifyStatus = report.VerifyStatus,
                VerifyRemark = report.VerifyRemark,
                VerifiedByName = report.VerifiedBy == null ? null
                    : Db.Users.Where(user => user.Id == report.VerifiedBy).Select(user => user.RealName ?? user.Username).FirstOrDefault(),
                VerifiedAt = report.VerifiedAt,
                DownloadUrl = "/api/inspections/" + report.Id + "/file",
            })
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    // 查询批次下的检测报告
    public Task<List<InspectionReport>> ListByBatchAsync(long batchId, CancellationToken cancellationToken = default)
    {
        return Db.InspectionReports.AsNoTracking()
            .Where(report => report.BatchId == batchId)
            .OrderByDescending(report => report.Id)
            .ToListAsync(cancellationToken);
    }

    // 统计待核验报告数量
    public Task<int> CountByVerifyStatusAsync(FSSystem.Enums.ReportVerifyStatus status, CancellationToken cancellationToken = default)
    {
        return Db.InspectionReports.AsNoTracking().CountAsync(report => report.VerifyStatus == status, cancellationToken);
    }

    // 统计检测报告总数
    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return Db.InspectionReports.AsNoTracking().CountAsync(cancellationToken);
    }
}

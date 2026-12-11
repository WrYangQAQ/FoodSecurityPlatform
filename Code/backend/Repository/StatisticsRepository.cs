using System.Data;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Enums;
using FSSystem.Helper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FSSystem.Repository;

// 统计查询仓储，集中处理管理端的聚合计算
public class StatisticsRepository : RepositoryBase
{
    // 统计使用的业务时区
    private readonly TimeZoneInfo _timeZone;

    // SQL Server AT TIME ZONE 使用的时区名
    private readonly string _sqlTimeZoneId;

    public StatisticsRepository(FoodSecurityDbContext dbContext, IOptions<StatisticsOptions> options) : base(dbContext)
    {
        _timeZone = BusinessTime.Resolve(options.Value.TimeZone);
        _sqlTimeZoneId = BusinessTime.ToSqlTimeZoneId(options.Value.TimeZone);
    }

    // 汇总管理端总览数字
    public async Task<DashboardDto> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var inspectionTotal = await Db.InspectionReports.AsNoTracking().CountAsync(cancellationToken);
        var qualified = await Db.InspectionReports.AsNoTracking()
            .CountAsync(report => report.Conclusion == InspectionConclusion.Qualified, cancellationToken);
        var dayStart = BusinessTime.DayStartUtc(_timeZone);
        var dayEnd = BusinessTime.DayStartUtc(_timeZone, -1);

        return new DashboardDto
        {
            BatchCount = await Db.Batches.AsNoTracking().CountAsync(cancellationToken),
            ProductCount = await Db.Products.AsNoTracking().CountAsync(cancellationToken),
            SubjectCount = await Db.Subjects.AsNoTracking().CountAsync(cancellationToken),
            PendingSubjectCount = await Db.Subjects.AsNoTracking().CountAsync(subject => subject.AuditStatus == SubjectAuditStatus.Pending, cancellationToken),
            StageRecordCount = await Db.StageRecords.AsNoTracking().CountAsync(record => record.Status == StageRecordStatus.Recorded, cancellationToken),
            ChainRecordCount = await Db.HashChainRecords.AsNoTracking().CountAsync(cancellationToken),
            QueryCount = await Db.QueryRecords.AsNoTracking().CountAsync(cancellationToken),
            TodayQueryCount = await Db.QueryRecords.AsNoTracking()
                .CountAsync(record => record.QueryTime >= dayStart && record.QueryTime < dayEnd, cancellationToken),
            ActiveRecallCount = await Db.Recalls.AsNoTracking().CountAsync(recall => recall.Status == RecallStatus.InProgress, cancellationToken),
            InspectionCount = inspectionTotal,
            PendingInspectionCount = await Db.InspectionReports.AsNoTracking().CountAsync(report => report.VerifyStatus == ReportVerifyStatus.Pending, cancellationToken),
            QualifiedRate = inspectionTotal == 0 ? 0 : Math.Round(qualified * 100m / inspectionTotal, 1),
            GeneratedAt = DateTime.UtcNow,
        };
    }

    // 统计最近若干天的扫码查询趋势
    public Task<List<TrendPointDto>> QueryTrendAsync(DateTime startUtc, CancellationToken cancellationToken = default)
    {
        return ReadTrendAsync("QueryRecords", "QueryTime", startUtc, cancellationToken);
    }

    // 统计最近若干天的批次登记趋势
    public Task<List<TrendPointDto>> BatchTrendAsync(DateTime startUtc, CancellationToken cancellationToken = default)
    {
        return ReadTrendAsync("Batches", "CreatedAt", startUtc, cancellationToken);
    }

    // 在数据库端按业务时区自然日聚合，只返回最多几十个日期计数
    private async Task<List<TrendPointDto>> ReadTrendAsync(string table, string column, DateTime startUtc, CancellationToken cancellationToken)
    {
        var connection = Db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = $"""
                SELECT CONVERT(date, (([{column}] AT TIME ZONE 'UTC') AT TIME ZONE @timeZone)) AS [Day], COUNT(*) AS [Count]
                FROM [{table}]
                WHERE [{column}] >= @startUtc
                GROUP BY CONVERT(date, (([{column}] AT TIME ZONE 'UTC') AT TIME ZONE @timeZone))
                ORDER BY [Day]
                """;

            var timeZone = command.CreateParameter();
            timeZone.ParameterName = "@timeZone";
            timeZone.DbType = DbType.String;
            timeZone.Value = _sqlTimeZoneId;
            command.Parameters.Add(timeZone);

            var start = command.CreateParameter();
            start.ParameterName = "@startUtc";
            start.DbType = DbType.DateTime2;
            start.Value = startUtc;
            command.Parameters.Add(start);

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var points = new List<TrendPointDto>();
            while (await reader.ReadAsync(cancellationToken))
            {
                points.Add(new TrendPointDto
                {
                    Date = reader.GetDateTime(0).ToString("yyyy-MM-dd"),
                    Count = reader.GetInt32(1),
                });
            }

            return points;
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }
    }

    // 按产品分类统计批次分布
    public async Task<List<CategoryDistributionDto>> CategoryDistributionAsync(CancellationToken cancellationToken = default)
    {
        return await Db.ProductCategories.AsNoTracking()
            .OrderBy(category => category.SortOrder)
            .Select(category => new CategoryDistributionDto
            {
                CategoryId = category.Id,
                CategoryName = category.Name,
                BatchCount = Db.Batches.Count(batch => Db.Products.Any(product => product.Id == batch.ProductId && product.CategoryId == category.Id)),
            })
            .ToListAsync(cancellationToken);
    }

    // 按主体统计环节录入活跃度，取录入量最高的若干主体
    public async Task<List<SubjectActivityDto>> SubjectActivityAsync(int top, CancellationToken cancellationToken = default)
    {
        var topSubjects = await Db.StageRecords.AsNoTracking()
            .Where(record => record.Status == StageRecordStatus.Recorded)
            .GroupBy(record => record.OperatorSubjectId)
            .Select(group => new
            {
                SubjectId = group.Key,
                StageCount = group.Count(),
                LastActiveAt = group.Max(record => record.RecordTime),
            })
            .OrderByDescending(item => item.StageCount)
            .Take(top)
            .ToListAsync(cancellationToken);

        if (topSubjects.Count == 0)
        {
            return [];
        }

        var subjectIds = topSubjects.Select(item => item.SubjectId).ToArray();
        var subjects = await Db.Subjects.AsNoTracking()
            .Where(subject => subjectIds.Contains(subject.Id))
            .Select(subject => new { subject.Id, subject.Name, subject.SubjectType })
            .ToListAsync(cancellationToken);

        // 先取出主体与批次的去重组合，再在内存中统计涉及批次数，避免复杂分组翻译
        var pairs = await Db.StageRecords.AsNoTracking()
            .Where(record => record.Status == StageRecordStatus.Recorded && subjectIds.Contains(record.OperatorSubjectId))
            .Select(record => new { record.OperatorSubjectId, record.BatchId })
            .Distinct()
            .ToListAsync(cancellationToken);

        var batchCounts = pairs.GroupBy(pair => pair.OperatorSubjectId)
            .ToDictionary(group => group.Key, group => group.Count());

        return topSubjects.Select(item =>
        {
            var subject = subjects.FirstOrDefault(entry => entry.Id == item.SubjectId);
            return new SubjectActivityDto
            {
                SubjectId = item.SubjectId,
                SubjectName = subject?.Name ?? "未知主体",
                SubjectType = subject?.SubjectType ?? SubjectType.Farmer,
                StageCount = item.StageCount,
                BatchCount = batchCounts.GetValueOrDefault(item.SubjectId),
                LastActiveAt = item.LastActiveAt,
            };
        }).ToList();
    }
}

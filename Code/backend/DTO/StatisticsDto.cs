using FSSystem.Enums;

namespace FSSystem.DTO;

// 管理端总览统计
public class DashboardDto
{
    // 批次总数
    public int BatchCount { get; set; }

    // 产品总数
    public int ProductCount { get; set; }

    // 主体总数
    public int SubjectCount { get; set; }

    // 待审核主体数量
    public int PendingSubjectCount { get; set; }

    // 环节记录总数
    public int StageRecordCount { get; set; }

    // 存证总数
    public int ChainRecordCount { get; set; }

    // 溯源查询总次数
    public int QueryCount { get; set; }

    // 今日查询次数
    public int TodayQueryCount { get; set; }

    // 进行中的召回数量
    public int ActiveRecallCount { get; set; }

    // 检测报告总数
    public int InspectionCount { get; set; }

    // 待核验报告数量
    public int PendingInspectionCount { get; set; }

    // 检测合格率，0~100，保留一位小数
    public decimal QualifiedRate { get; set; }

    // 统计生成时间
    public DateTime GeneratedAt { get; set; }
}

// 按天统计的趋势点
public class TrendPointDto
{
    // 日期，格式 yyyy-MM-dd
    public string Date { get; set; } = string.Empty;

    // 当天数量
    public int Count { get; set; }
}

// 分类分布统计
public class CategoryDistributionDto
{
    // 分类 Id
    public int CategoryId { get; set; }

    // 分类名称
    public string CategoryName { get; set; } = string.Empty;

    // 批次数
    public int BatchCount { get; set; }
}

// 主体活跃度统计
public class SubjectActivityDto
{
    // 主体 Id
    public long SubjectId { get; set; }

    // 主体名称
    public string SubjectName { get; set; } = string.Empty;

    // 主体类型值
    public SubjectType SubjectType { get; set; }

    // 主体类型文字
    public string SubjectTypeText { get; set; } = string.Empty;

    // 录入环节数
    public int StageCount { get; set; }

    // 涉及批次数
    public int BatchCount { get; set; }

    // 最近活跃时间
    public DateTime? LastActiveAt { get; set; }
}

using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 检测报告提交请求，文件通过 multipart 单独上传
public class InspectionSubmitRequest
{
    // 所属批次
    [Range(1, long.MaxValue, ErrorMessage = "请选择批次")]
    public long BatchId { get; set; }

    // 报告编号
    [Required(ErrorMessage = "请输入报告编号")]
    [StringLength(50, MinimumLength = 2)]
    public string ReportNo { get; set; } = string.Empty;

    // 报告名称
    [Required(ErrorMessage = "请输入报告名称")]
    [StringLength(100, MinimumLength = 2)]
    public string ReportName { get; set; } = string.Empty;

    // 实际检测时间
    [Required(ErrorMessage = "请选择检测时间")]
    public DateTime? InspectedAt { get; set; }

    // 检测结论
    [Required(ErrorMessage = "请选择检测结论")]
    public InspectionConclusion Conclusion { get; set; }

    // 检测项目与结果的 JSON 文本
    [StringLength(20000)]
    public string? ItemsJson { get; set; }
}

// 检测报告详情
public class InspectionReportDto
{
    // 报告 Id
    public long Id { get; set; }

    // 批次 Id
    public long BatchId { get; set; }

    // 批次号
    public string BatchNo { get; set; } = string.Empty;

    // 产品名称
    public string ProductName { get; set; } = string.Empty;

    // 报告编号
    public string ReportNo { get; set; } = string.Empty;

    // 报告名称
    public string ReportName { get; set; } = string.Empty;

    // 检测机构 Id
    public long InspectionSubjectId { get; set; }

    // 检测机构名称
    public string AgencyName { get; set; } = string.Empty;

    // 检测时间
    public DateTime InspectedAt { get; set; }

    // 检测结论值
    public InspectionConclusion Conclusion { get; set; }

    // 检测结论文字
    public string ConclusionText { get; set; } = string.Empty;

    // 检测项目 JSON
    public string? ItemsJson { get; set; }

    // 附件原名
    public string OriginalFileName { get; set; } = string.Empty;

    // 文件扩展名
    public string FileType { get; set; } = string.Empty;

    // 文件大小
    public long FileSize { get; set; }

    // 文件摘要前 12 位
    public string FileHashShort { get; set; } = string.Empty;

    // 上传人名称
    public string UploadedByName { get; set; } = string.Empty;

    // 上传时间
    public DateTime UploadedAt { get; set; }

    // 核验状态值
    public ReportVerifyStatus VerifyStatus { get; set; }

    // 核验状态文字
    public string VerifyStatusText { get; set; } = string.Empty;

    // 核验意见
    public string? VerifyRemark { get; set; }

    // 核验人名称
    public string? VerifiedByName { get; set; }

    // 核验时间
    public DateTime? VerifiedAt { get; set; }

    // 文件下载地址
    public string DownloadUrl { get; set; } = string.Empty;

    // 存证编号
    public string? EvidenceNo { get; set; }
}

// 检测报告核验请求
public class InspectionVerifyRequest
{
    // 是否核验通过
    [Required(ErrorMessage = "请选择核验结论")]
    public bool? Approved { get; set; }

    // 核验意见
    [StringLength(255)]
    public string? Remark { get; set; }
}

// 检测报告查询条件
public class InspectionQuery : PageQuery
{
    // 批次筛选
    public long? BatchId { get; set; }

    // 检测机构筛选
    public long? InspectionSubjectId { get; set; }

    // 核验状态筛选
    public ReportVerifyStatus? VerifyStatus { get; set; }

    // 报告编号或名称关键字
    [StringLength(100)]
    public string? Keyword { get; set; }
}

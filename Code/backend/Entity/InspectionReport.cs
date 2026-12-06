using FSSystem.Enums;

namespace FSSystem.Entity;

public class InspectionReport
{
    // 主键
    public long Id { get; set; }

    // 批次
    public long BatchId { get; set; }

    // 报告编号
    public string ReportNo { get; set; } = null!;

    // 报告名称
    public string ReportName { get; set; } = null!;

    // 出具报告的检测机构
    public long InspectionSubjectId { get; set; }

    // 实际检测时间
    public DateTime InspectedAt { get; set; }

    // 0待判定 1合格 2不合格
    public InspectionConclusion Conclusion { get; set; }

    // 检测项目及结果结构化 JSON
    public string? ItemsJson { get; set; }

    // 上传原名
    public string OriginalFileName { get; set; } = null!;

    // 服务端随机名
    public string StoredFileName { get; set; } = null!;

    // 相对路径
    public string FilePath { get; set; } = null!;

    // 扩展名，白名单
    public string FileType { get; set; } = null!;

    // 字节数
    public long FileSize { get; set; }

    // 文件 SHA-256
    public string FileHash { get; set; } = null!;

    // 上传人
    public long UploadedBy { get; set; }

    // 上传时间
    public DateTime UploadedAt { get; set; }

    // 0待核验 1核验通过 2核验驳回
    public ReportVerifyStatus VerifyStatus { get; set; }

    // 核验意见
    public string? VerifyRemark { get; set; }

    // 核验人，REGULATOR
    public long? VerifiedBy { get; set; }

    // 核验时间
    public DateTime? VerifiedAt { get; set; }
}

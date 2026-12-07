using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 主体档案详情，敏感字段统一输出脱敏值
public class SubjectDto
{
    // 主体 Id
    public long Id { get; set; }

    // 关联账号 Id
    public long UserId { get; set; }

    // 关联账号登录名
    public string Username { get; set; } = string.Empty;

    // 主体类型值
    public SubjectType SubjectType { get; set; }

    // 主体类型文字
    public string SubjectTypeText { get; set; } = string.Empty;

    // 主体名称
    public string Name { get; set; } = string.Empty;

    // 营业执照或资质编号，脱敏输出
    public string? LicenseNoMasked { get; set; }

    // 地址
    public string? Address { get; set; }

    // 联系电话，脱敏输出
    public string? ContactPhoneMasked { get; set; }

    // 审核状态值
    public SubjectAuditStatus AuditStatus { get; set; }

    // 审核状态文字
    public string AuditStatusText { get; set; } = string.Empty;

    // 资料版本号，审核请求需回传该版本
    public int Version { get; set; }

    // 审核意见
    public string? AuditRemark { get; set; }

    // 审核人名称
    public string? AuditorName { get; set; }

    // 审核时间
    public DateTime? AuditedAt { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 资质附件列表
    public IReadOnlyList<QualificationDto> Qualifications { get; set; } = Array.Empty<QualificationDto>();
}

// 主体资质附件信息
public class QualificationDto
{
    // 附件 Id
    public long Id { get; set; }

    // 上传原名
    public string OriginalFileName { get; set; } = string.Empty;

    // 扩展名
    public string FileType { get; set; } = string.Empty;

    // 文件大小
    public long FileSize { get; set; }

    // 文件摘要前 12 位，用于人工核对
    public string FileHashShort { get; set; } = string.Empty;

    // 上传时间
    public DateTime UploadedAt { get; set; }

    // 文件下载地址
    public string DownloadUrl { get; set; } = string.Empty;
}

// 主体资料修改请求
public class SubjectUpdateRequest
{
    // 主体名称
    [Required(ErrorMessage = "请输入主体名称")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "主体名称长度需在 2~100 个字符之间")]
    public string Name { get; set; } = string.Empty;

    // 营业执照或资质编号
    [StringLength(50)]
    public string? LicenseNo { get; set; }

    // 地址
    [StringLength(255)]
    public string? Address { get; set; }

    // 联系电话
    [StringLength(20)]
    public string? ContactPhone { get; set; }
}

// 监管人员审核主体请求
public class SubjectAuditRequest
{
    // 是否审核通过
    [Required(ErrorMessage = "请选择审核结论")]
    public bool? Approved { get; set; }

    // 审核意见
    [StringLength(255)]
    public string? Remark { get; set; }

    // 监管人员查看资料时的版本号，资料已变化时服务端返回 409
    [Range(1, int.MaxValue, ErrorMessage = "缺少主体资料版本号，请刷新后重试")]
    public int Version { get; set; }
}

// 主体列表查询条件
public class SubjectQuery : PageQuery
{
    // 名称或统一社会信用代码关键字
    [StringLength(100)]
    public string? Keyword { get; set; }

    // 主体类型筛选
    public SubjectType? SubjectType { get; set; }

    // 审核状态筛选
    public SubjectAuditStatus? AuditStatus { get; set; }
}

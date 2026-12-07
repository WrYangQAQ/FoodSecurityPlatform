using FSSystem.Enums;

namespace FSSystem.Entity;

public class Subject
{
    // 主键
    public long Id { get; set; }

    // 关联账号，1:1
    public long UserId { get; set; }

    // 1农户 2生产企业 3检测机构
    public SubjectType SubjectType { get; set; }

    // 主体名称
    public string Name { get; set; } = null!;

    // 营业执照/资质编号
    public string? LicenseNo { get; set; }

    // 地址
    public string? Address { get; set; }

    // 联系电话
    public string? ContactPhone { get; set; }

    // 0待审核 1通过 2驳回
    public SubjectAuditStatus AuditStatus { get; set; }

    // 审核意见
    public string? AuditRemark { get; set; }

    // 审核人，REGULATOR
    public long? AuditedBy { get; set; }

    // 审核时间
    public DateTime? AuditedAt { get; set; }

    // 资料版本号，资料或资质变更时递增，用于审核绑定查看版本
    public int Version { get; set; } = 1;

    // 创建时间
    public DateTime CreatedAt { get; set; }
}

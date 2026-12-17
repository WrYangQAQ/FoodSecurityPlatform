using System.ComponentModel.DataAnnotations;
using FSSystem.Enums;

namespace FSSystem.DTO;

// 审计日志信息
public class AuditLogDto
{
    // 日志 Id
    public long Id { get; set; }

    // 操作人 Id
    public long? UserId { get; set; }

    // 操作人名称
    public string? Username { get; set; }

    // 操作动作
    public string Action { get; set; } = string.Empty;

    // 所属模块
    public string Module { get; set; } = string.Empty;

    // 目标类型
    public string? TargetType { get; set; }

    // 目标 Id
    public string? TargetId { get; set; }

    // 操作结果值
    public AuditResult Result { get; set; }

    // 操作结果文字
    public string ResultText { get; set; } = string.Empty;

    // 失败错误码
    public string? ErrorCode { get; set; }

    // 详情，已脱敏
    public string? Detail { get; set; }

    // 客户端 IP
    public string? Ip { get; set; }

    // 客户端 UA
    public string? UserAgent { get; set; }

    // 操作时间
    public DateTime CreatedAt { get; set; }
}

// 审计日志查询条件
public class AuditLogQuery : PageQuery
{
    // 操作动作筛选
    [StringLength(50)]
    public string? Action { get; set; }

    // 所属模块筛选
    [StringLength(50)]
    public string? Module { get; set; }

    // 操作结果筛选
    public AuditResult? Result { get; set; }

    // 操作人 Id 筛选
    public long? UserId { get; set; }

    // 开始时间
    public DateTime? StartTime { get; set; }

    // 结束时间
    public DateTime? EndTime { get; set; }
}

// 管理端用户信息
public class UserAdminDto
{
    // 用户 Id
    public long Id { get; set; }

    // 登录名
    public string Username { get; set; } = string.Empty;

    // 真实姓名
    public string? RealName { get; set; }

    // 账号状态值
    public UserStatus Status { get; set; }

    // 账号状态文字
    public string StatusText { get; set; } = string.Empty;

    // 角色编码集合
    public string[] Roles { get; set; } = Array.Empty<string>();

    // 角色名称集合
    public string[] RoleNames { get; set; } = Array.Empty<string>();

    // 连续登录失败次数
    public int FailedLoginCount { get; set; }

    // 锁定截止时间
    public DateTime? LockoutEnd { get; set; }

    // 最后登录时间
    public DateTime? LastLoginAt { get; set; }

    // 创建时间
    public DateTime CreatedAt { get; set; }

    // 关联主体名称
    public string? SubjectName { get; set; }
}

// 用户列表查询条件
public class UserAdminQuery : PageQuery
{
    // 用户名或姓名关键字
    [StringLength(50)]
    public string? Keyword { get; set; }

    // 角色筛选
    [StringLength(32)]
    public string? Role { get; set; }

    // 状态筛选
    public UserStatus? Status { get; set; }
}

// 角色分配请求
public class AssignRolesRequest
{
    // 需要分配的角色编码集合，至少保留一个角色
    [Required(ErrorMessage = "请选择角色")]
    [MinLength(1, ErrorMessage = "至少保留一个角色")]
    public string[] Roles { get; set; } = Array.Empty<string>();
}

// 账号状态调整请求
public class UserStatusRequest
{
    // 目标状态，只允许正常与禁用
    [Required(ErrorMessage = "请选择账号状态")]
    public UserStatus Status { get; set; }

    // 操作原因，写入审计日志
    [StringLength(255)]
    public string? Reason { get; set; }
}

// 备份记录信息
public class BackupDto
{
    // 备份 Id
    public long Id { get; set; }

    // 备份文件名
    public string BackupName { get; set; } = string.Empty;

    // 备份类型值
    public BackupType BackupType { get; set; }

    // 备份类型文字
    public string BackupTypeText { get; set; } = string.Empty;

    // 备份文件大小
    public long? FileSize { get; set; }

    // 备份文件摘要
    public string? Checksum { get; set; }

    // 是否成功
    public bool Success { get; set; }

    // 失败原因
    public string? ErrorMessage { get; set; }

    // 是否完成恢复验证
    public bool RestoreVerified { get; set; }

    // 恢复验证时间
    public DateTime? RestoreVerifiedAt { get; set; }

    // 是否完成完整性校验
    public bool IntegrityVerified { get; set; }

    // 完整性校验时间
    public DateTime? IntegrityVerifiedAt { get; set; }

    // 操作人名称
    public string CreatedByName { get; set; } = string.Empty;

    // 备份时间
    public DateTime CreatedAt { get; set; }
}

// 系统运行信息
public class SystemInfoDto
{
    // 系统名称
    public string Name { get; set; } = string.Empty;

    // 版本号
    public string Version { get; set; } = string.Empty;

    // 服务器时间
    public DateTime ServerTime { get; set; }

    // 数据库连接是否正常
    public bool DatabaseAvailable { get; set; }

    // 文件存储目录
    public string StorageRoot { get; set; } = string.Empty;

    // 已上传文件数量
    public int FileCount { get; set; }

    // 哈希链存证总数
    public int ChainRecordCount { get; set; }
}

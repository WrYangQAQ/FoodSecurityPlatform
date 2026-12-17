using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enum;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.AspNetCore.Identity;

namespace FSSystem.Service;

// 系统管理服务：账号管理、审计日志查询与系统运行信息
public class SystemService
{
    // 用户仓储
    private readonly UserRepository _userRepository;

    // 主体仓储
    private readonly SubjectRepository _subjectRepository;

    // 审计日志仓储
    private readonly AuditRepository _auditRepository;

    // 哈希链仓储
    private readonly HashChainRepository _chainRepository;

    // 文件存储服务
    private readonly FileStorageService _fileStorage;

    // 密码哈希器
    private readonly IPasswordHasher<User> _passwordHasher;

    // 审计日志服务
    private readonly AuditService _auditService;

    public SystemService(UserRepository userRepository, SubjectRepository subjectRepository, AuditRepository auditRepository,
        HashChainRepository chainRepository, FileStorageService fileStorage, IPasswordHasher<User> passwordHasher, AuditService auditService)
    {
        _userRepository = userRepository;
        _subjectRepository = subjectRepository;
        _auditRepository = auditRepository;
        _chainRepository = chainRepository;
        _fileStorage = fileStorage;
        _passwordHasher = passwordHasher;
        _auditService = auditService;
    }

    // 分页查询账号列表，带出角色与关联主体
    public async Task<PagedResult<UserAdminDto>> ListUsersAsync(UserAdminQuery query, CancellationToken cancellationToken = default)
    {
        var (users, total) = await _userRepository.ListAsync(query, cancellationToken);
        var items = new List<UserAdminDto>(users.Count);

        foreach (var user in users)
        {
            var roles = await _userRepository.GetRolesAsync(user.Id, cancellationToken);
            var subject = await _subjectRepository.FindByUserIdAsync(user.Id, false, cancellationToken);
            items.Add(new UserAdminDto
            {
                Id = user.Id,
                Username = user.Username,
                RealName = user.RealName,
                Status = user.Status,
                StatusText = EnumText.UserStatus(user.Status),
                Roles = roles.Select(role => role.Code).ToArray(),
                RoleNames = roles.Select(role => role.Name).ToArray(),
                FailedLoginCount = user.FailedLoginCount,
                LockoutEnd = user.LockoutEnd,
                LastLoginAt = user.LastLoginAt,
                CreatedAt = user.CreatedAt,
                SubjectName = subject?.Name,
            });
        }

        return PagedResult<UserAdminDto>.Create(items, total, query);
    }

    // 调整账号角色，禁止管理员移除自己的管理员角色
    public async Task AssignRolesAsync(long adminId, string? adminName, long userId, AssignRolesRequest request, CancellationToken cancellationToken = default)
    {
        var roles = request.Roles.Where(code => !string.IsNullOrWhiteSpace(code)).Select(code => code.Trim().ToUpperInvariant()).Distinct().ToArray();
        if (roles.Length == 0)
        {
            throw new BusinessException("至少保留一个角色");
        }

        // 角色变更与令牌版本递增在同一事务和用户行锁内完成
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _userRepository.LockUserRowAsync(userId, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            var user = await _userRepository.FindByIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            if (userId == adminId && !roles.Contains(RoleCodes.Admin))
            {
                throw BusinessException.Conflict("不能移除自己的管理员角色");
            }

            await _userRepository.AssignRolesAsync(userId, roles, cancellationToken);

            // 角色变化后提升令牌版本，强制目标账号重新登录获取新角色
            user.TokenVersion++;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(adminId, adminName, "ASSIGN_ROLES", "System", "User", userId.ToString(),
                $"调整账号 {user.Username} 的角色为 {string.Join(',', roles)}");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 启用或禁用账号，禁用后立即让该账号全部令牌失效
    public async Task SetStatusAsync(long adminId, string? adminName, long userId, UserStatusRequest request, CancellationToken cancellationToken = default)
    {
        if (userId == adminId)
        {
            throw BusinessException.Conflict("不能修改自己的账号状态");
        }

        if (request.Status is not (UserStatus.Active or UserStatus.Disabled))
        {
            throw new BusinessException("只允许设置为正常或禁用");
        }

        // 禁用与令牌撤销、登录签发共用用户行锁和同一事务，避免禁用期间留下可用刷新令牌
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _userRepository.LockUserRowAsync(userId, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            var user = await _userRepository.FindByIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            // 启用任何账号（含先禁用再启用）都必须确认关联主体已审核通过，防止绕过监管流程
            if (request.Status == UserStatus.Active)
            {
                var subject = await _subjectRepository.FindByUserIdAsync(user.Id, false, cancellationToken);
                if (subject == null && user.Status == UserStatus.PendingReview)
                {
                    throw BusinessException.Conflict("账号缺少主体档案，请通过主体审核流程启用");
                }

                if (subject != null && subject.AuditStatus != SubjectAuditStatus.Approved)
                {
                    throw BusinessException.Conflict("关联主体尚未通过资质审核，不能启用该账号，请先在主体审核中通过");
                }
            }

            user.Status = request.Status;
            user.UpdatedAt = DateTime.UtcNow;

            if (request.Status == UserStatus.Disabled)
            {
                user.TokenVersion++;
                user.LockoutEnd = null;
                await _userRepository.RevokeAllRefreshTokensAsync(userId, cancellationToken);
            }
            else
            {
                // 恢复账号时清理历史失败计数与锁定时间，用户可以立即登录
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
            }

            await _userRepository.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(adminId, adminName, request.Status == UserStatus.Active ? "ENABLE_USER" : "DISABLE_USER",
                "System", "User", userId.ToString(), $"{(request.Status == UserStatus.Active ? "启用" : "禁用")}账号 {user.Username}：{request.Reason}");
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 管理员重置账号密码，返回一次性新密码
    public async Task<ResetPasswordResultDto> ResetPasswordAsync(long adminId, string? adminName, long userId, CancellationToken cancellationToken = default)
    {
        // 与登录共用用户行锁，避免旧密码登录在重置完成后签发新的刷新令牌
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _userRepository.LockUserRowAsync(userId, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            var user = await _userRepository.FindByIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.NotFound("用户不存在");

            // 新密码满足字母加数字强度要求，只在本次响应中返回
            var newPassword = $"Aa1{HashHelper.CreateRandomHex(4)}";
            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
            user.TokenVersion++;
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.SaveChangesAsync(cancellationToken);
            await _userRepository.RevokeAllRefreshTokensAsync(userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(adminId, adminName, "RESET_PASSWORD", "System", "User", userId.ToString(), $"重置账号 {user.Username} 的密码");

            return new ResetPasswordResultDto { UserId = userId, NewPassword = newPassword };
        }
        catch
        {
            if (!committed)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    // 分页查询审计日志
    public async Task<PagedResult<AuditLogDto>> ListAuditLogsAsync(AuditLogQuery query, CancellationToken cancellationToken = default)
    {
        var (items, total) = await _auditRepository.ListAsync(query, cancellationToken);
        foreach (var item in items)
        {
            item.ResultText = EnumText.AuditResult(item.Result);
            item.Ip = MaskHelper.Text(item.Ip, 45);
        }

        return PagedResult<AuditLogDto>.Create(items, total, query);
    }

    // 汇总系统运行信息，数据库异常时仍返回基础信息
    public async Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken cancellationToken = default)
    {
        var info = new SystemInfoDto
        {
            Name = "基于哈希链的食品安全溯源平台",
            Version = typeof(SystemService).Assembly.GetName().Version?.ToString() ?? "1.0.0",
            ServerTime = DateTime.UtcNow,
            StorageRoot = _fileStorage.RootPath,
        };

        try
        {
            info.ChainRecordCount = await _chainRepository.CountAsync(cancellationToken);
            info.DatabaseAvailable = true;
        }
        catch (Exception)
        {
            info.DatabaseAvailable = false;
        }

        info.FileCount = _fileStorage.CountFiles();
        return info;
    }
}

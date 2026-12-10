using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enum;
using FSSystem.Enums;
using FSSystem.Exceptions;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 认证服务：注册、验证码登录、刷新令牌轮换、改密与个人资料
public class AuthService
{
    // 用户名格式校验规则
    private static readonly Regex UsernameRegex = new("^[A-Za-z0-9_]{3,50}$", RegexOptions.Compiled);

    // 用户与角色数据访问
    private readonly UserRepository _userRepository;

    // 主体档案数据访问
    private readonly SubjectRepository _subjectRepository;

    // 密码哈希器，内部自带随机盐与迭代参数
    private readonly IPasswordHasher<User> _passwordHasher;

    // 验证码服务
    private readonly CaptchaService _captchaService;

    // 令牌服务
    private readonly TokenService _tokenService;

    // 审计日志服务
    private readonly AuditService _auditService;

    // 安全策略配置
    private readonly SecurityOptions _securityOptions;

    // 刷新结果短时重试加密器，状态落库
    private readonly IDataProtector _retryProtector;

    // 当前请求上下文，用于记录令牌来源
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuthService(
        UserRepository userRepository,
        SubjectRepository subjectRepository,
        IPasswordHasher<User> passwordHasher,
        CaptchaService captchaService,
        TokenService tokenService,
        AuditService auditService,
        IOptions<SecurityOptions> securityOptions,
        IDataProtectionProvider dataProtectionProvider,
        IHttpContextAccessor httpContextAccessor)
    {
        _userRepository = userRepository;
        _subjectRepository = subjectRepository;
        _passwordHasher = passwordHasher;
        _captchaService = captchaService;
        _tokenService = tokenService;
        _auditService = auditService;
        _securityOptions = securityOptions.Value;
        _retryProtector = dataProtectionProvider.CreateProtector("FSSystem.RefreshRetry.v1");
        _httpContextAccessor = httpContextAccessor;
    }

    // 获取新的图形验证码
    public CaptchaResponse GetCaptcha()
    {
        return _captchaService.Generate();
    }

    // 注册消费者账号，注册后即可登录
    public async Task<long> RegisterConsumerAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var username = NormalizeUsername(request.UserName);
        ValidatePassword(request.Password, request.ConfirmPassword);

        if (await _userRepository.ExistsByUsernameAsync(username, cancellationToken))
        {
            throw new BusinessException("用户名已被占用", ResponseCode.UserNameAlreadyExists);
        }

        var user = new User
        {
            Username = username,
            RealName = NormalizeOptional(request.RealName),
            Status = UserStatus.Active,
            TokenVersion = 1,
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        var userId = await _userRepository.AddUserWithRoleAsync(user, RoleCodes.Consumer, cancellationToken);
        await _auditService.SuccessAsync(userId, username, "REGISTER", "Auth", "User", userId.ToString(), "消费者注册");

        return userId;
    }

    // 注册农户、企业或检测机构账号，同时创建待审核的主体档案
    public async Task<long> RegisterSubjectAsync(RegisterSubjectRequest request, CancellationToken cancellationToken = default)
    {
        var username = NormalizeUsername(request.UserName);
        ValidatePassword(request.Password, request.ConfirmPassword);

        if (request.SubjectType is not (SubjectType.Farmer or SubjectType.Enterprise or SubjectType.InspectionAgency))
        {
            throw new BusinessException("主体类型不合法");
        }

        if (await _userRepository.ExistsByUsernameAsync(username, cancellationToken))
        {
            throw new BusinessException("用户名已被占用", ResponseCode.UserNameAlreadyExists);
        }

        var roleCode = request.SubjectType switch
        {
            SubjectType.Farmer => RoleCodes.Farmer,
            SubjectType.Enterprise => RoleCodes.Enterprise,
            _ => RoleCodes.Inspector,
        };

        var user = new User
        {
            Username = username,
            RealName = NormalizeOptional(request.RealName),
            Status = UserStatus.PendingReview,
            TokenVersion = 1,
        };

        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        var subject = new Subject
        {
            SubjectType = request.SubjectType,
            Name = request.SubjectName.Trim(),
            LicenseNo = NormalizeOptional(request.LicenseNo),
            Address = NormalizeOptional(request.Address),
            ContactPhone = NormalizeOptional(request.ContactPhone),
            AuditStatus = SubjectAuditStatus.Pending,
        };

        var userId = await _userRepository.AddUserWithSubjectAsync(user, roleCode, subject, cancellationToken);
        await _auditService.SuccessAsync(userId, username, "REGISTER_SUBJECT", "Auth", "Subject", subject.Id.ToString(),
            $"注册{EnumText.SubjectType(request.SubjectType)}主体：{subject.Name}，等待监管审核");

        return userId;
    }

    // 校验验证码与密码，处理失败计数与锁定后签发令牌
    public async Task<TokenResultDto> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        // 先校验验证码，失败不暴露账号是否存在
        if (_securityOptions.RequireCaptcha && !_captchaService.ValidateAndConsume(request.CaptchaId, request.CaptchaCode))
        {
            await _auditService.FailAsync(null, request.UserName, "LOGIN", "Auth", "User", null, "验证码校验失败", "CAPTCHA_INVALID");
            throw new BusinessException("验证码错误或已过期", ResponseCode.InvalidVerificationCode);
        }

        var username = request.UserName.Trim();
        var candidate = await _userRepository.FindByUsernameAsync(username, false, cancellationToken);
        if (candidate is null)
        {
            await _auditService.FailAsync(null, username, "LOGIN", "Auth", "User", null, "账号不存在", "USER_NOT_FOUND");
            throw new BusinessException("用户名或密码错误", ResponseCode.InvalidCredentials);
        }

        // 登录签发与改密、重置密码、退出共用用户行锁，避免旧密码登录在改密后写入新的刷新令牌
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _userRepository.LockUserRowAsync(candidate.Id, cancellationToken)
                ?? throw new BusinessException("用户名或密码错误", ResponseCode.InvalidCredentials);

            // 持锁后重新读取账号，后续校验、计数与令牌签发都基于这份最新状态
            var user = await _userRepository.FindByIdAsync(candidate.Id, true, cancellationToken)
                ?? throw new BusinessException("用户不存在", ResponseCode.UserNotFound);

            // 管理员锁定或登录失败锁定都拒绝登录
            if (user.Status == UserStatus.Locked || (user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow))
            {
                var remaining = user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTime.UtcNow
                    ? $"请于 {Math.Ceiling((user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes)} 分钟后重试"
                    : "请联系管理员解锁";
                await _auditService.FailAsync(user.Id, username, "LOGIN", "Auth", "User", user.Id.ToString(), "账号处于锁定状态", "USER_LOCKED");
                throw new BusinessException($"账号已被锁定，{remaining}", ResponseCode.TooManyVerifyCode);
            }

            if (user.Status == UserStatus.Disabled)
            {
                await _auditService.FailAsync(user.Id, username, "LOGIN", "Auth", "User", user.Id.ToString(), "账号已禁用", "USER_DISABLED");
                throw new BusinessException("账号已被禁用，请联系管理员", ResponseCode.Forbidden);
            }

            // 待审核账号允许登录，但业务写操作会校验主体资质；这样主体可以在审核前补交材料

            // 校验密码哈希，失败时在行锁内累计次数并在达到上限时锁定
            var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (verifyResult == PasswordVerificationResult.Failed)
            {
                user.FailedLoginCount++;
                var maxFailures = Math.Max(3, _securityOptions.MaxLoginFailures);

                string message;
                string errorCode;
                if (user.FailedLoginCount >= maxFailures)
                {
                    user.LockoutEnd = DateTime.UtcNow.AddMinutes(Math.Max(1, _securityOptions.LockoutMinutes));
                    user.FailedLoginCount = 0;
                    message = $"密码连续错误 {maxFailures} 次，账号已锁定 {_securityOptions.LockoutMinutes} 分钟";
                    errorCode = "PASSWORD_LOCKED";
                }
                else
                {
                    message = $"用户名或密码错误，还可尝试 {maxFailures - user.FailedLoginCount} 次";
                    errorCode = "PASSWORD_INVALID";
                }

                user.UpdatedAt = DateTime.UtcNow;
                await _userRepository.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                committed = true;

                await _auditService.FailAsync(user.Id, username, "LOGIN", "Auth", "User", user.Id.ToString(),
                    errorCode == "PASSWORD_LOCKED" ? "密码错误达到上限，账号锁定" : "密码错误", errorCode);
                throw new BusinessException(message, ResponseCode.InvalidCredentials);
            }

            // 登录成功：重置失败计数、记录登录时间，必要时升级密码哈希
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.LastLoginAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
            if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
            }

            await _userRepository.SaveChangesAsync(cancellationToken);

            // 刷新令牌在同一事务内写入，改密/重置/退出必须等待本次登录提交后才能继续
            var result = await IssueTokensAsync(user, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(user.Id, user.Username, "LOGIN", "Auth", "User", user.Id.ToString(), "登录成功");
            return result;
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

    // 刷新令牌轮换：旧令牌立即失效，重复使用旧令牌会撤销该用户全部令牌
    public async Task<TokenResultDto> RefreshAsync(string refreshToken, string? requestId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            throw new BusinessException("缺少刷新令牌", ResponseCode.InvalidParameter);
        }

        var hash = TokenService.HashRefreshToken(refreshToken);
        var stored = await _userRepository.FindRefreshTokenAsync(hash, false, cancellationToken);
        if (stored is null)
        {
            throw new BusinessException("刷新令牌无效，请重新登录", ResponseCode.InvalidCredentials);
        }

        // 整个轮换过程在事务内完成，并对用户行加锁，避免并发请求各换一次令牌
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            var user = await _userRepository.LockUserRowAsync(stored.UserId, cancellationToken)
                ?? throw new BusinessException("用户不存在", ResponseCode.UserNotFound);

            if (user.Status is not (UserStatus.Active or UserStatus.PendingReview))
            {
                throw new BusinessException("账号状态异常，无法刷新登录状态", ResponseCode.Forbidden);
            }

            // 持锁后重新读取令牌，拿到最新的撤销状态
            var tracked = await _userRepository.FindRefreshTokenByIdAsync(stored.Id, true, cancellationToken);
            if (tracked is null)
            {
                throw new BusinessException("刷新令牌状态异常，请重新登录", ResponseCode.InvalidCredentials);
            }

            if (tracked.RevokedAt.HasValue)
            {
                // 访问到过期重试状态时顺带清理，减少敏感密文留存
                if (tracked.RetryExpiresAt.HasValue && tracked.RetryExpiresAt <= DateTime.UtcNow)
                {
                    tracked.RetryRequestId = null;
                    tracked.RetryExpiresAt = null;
                    tracked.RetryTokenVersion = null;
                    tracked.ReplacementTokenCipher = null;
                    await _userRepository.SaveChangesAsync(cancellationToken);
                }

                // 数据库中的安全重试状态可跨进程重启，且能区分正常后继轮换与安全撤销
                var retry = await TryGetDatabaseRetryAsync(tracked, user, requestId, cancellationToken);
                if (retry.Status == RetryLookupStatus.Hit)
                {
                    return retry.Result!;
                }

                if (retry.Status == RetryLookupStatus.Rotated)
                {
                    throw BusinessException.Conflict("刷新令牌已被后续轮换，请使用最新令牌");
                }

                // 超出安全重试窗口或请求标识不匹配，视为令牌泄露，撤销该用户全部令牌
                await _userRepository.RevokeAllRefreshTokensAsync(user.Id, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                committed = true;
                await _auditService.FailAsync(user.Id, user.Username, "REFRESH_REUSE", "Auth", "RefreshToken", tracked.Id.ToString(),
                    "检测到已撤销令牌被重复使用，已撤销全部令牌", "TOKEN_REUSE");
                throw new BusinessException("刷新令牌已失效，请重新登录", ResponseCode.InvalidCredentials);
            }

            if (tracked.ExpiresAt <= DateTime.UtcNow)
            {
                throw new BusinessException("刷新令牌已过期，请重新登录", ResponseCode.InvalidCredentials);
            }

            var (raw, newHash, expiresAt) = _tokenService.CreateRefreshToken();

            // 窗口内安全重试所需元信息随旧令牌一起落库，重启或缓存驱逐不影响
            var retryRequestId = string.IsNullOrWhiteSpace(requestId) || _securityOptions.RefreshRetrySeconds <= 0
                ? null
                : requestId.Trim();
            var retryExpiresAt = retryRequestId == null
                ? (DateTime?)null
                : DateTime.UtcNow.AddSeconds(_securityOptions.RefreshRetrySeconds);
            string? replacementCipher = null;
            if (retryRequestId != null)
            {
                try
                {
                    replacementCipher = _retryProtector.Protect(raw);
                }
                catch (CryptographicException)
                {
                    // 加密不可用时关闭本次重试能力，但不阻断正常刷新
                    retryRequestId = null;
                    retryExpiresAt = null;
                }
            }

            // 条件更新确保同一旧令牌只会被成功轮换一次，受影响行数为 0 说明已被并发使用
            var revoked = await _userRepository.TryRevokeRefreshTokenAsync(tracked.Id, newHash, retryRequestId,
                retryExpiresAt, retryRequestId == null ? null : user.TokenVersion, replacementCipher, cancellationToken);
            if (!revoked)
            {
                var retry = await TryGetDatabaseRetryAsync(tracked, user, requestId, cancellationToken);
                if (retry.Status == RetryLookupStatus.Hit)
                {
                    return retry.Result!;
                }

                if (retry.Status == RetryLookupStatus.Rotated)
                {
                    throw BusinessException.Conflict("刷新令牌已被后续轮换，请使用最新令牌");
                }

                await _userRepository.RevokeAllRefreshTokensAsync(user.Id, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                committed = true;
                await _auditService.FailAsync(user.Id, user.Username, "REFRESH_CONFLICT", "Auth", "RefreshToken", tracked.Id.ToString(),
                    "并发使用同一刷新令牌，已撤销全部令牌", "TOKEN_REUSE");
                throw new BusinessException("刷新令牌已失效，请重新登录", ResponseCode.InvalidCredentials);
            }

            var context = _httpContextAccessor.HttpContext;
            await _userRepository.AddRefreshTokenAsync(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = newHash,
                ExpiresAt = expiresAt,
                CreatedAt = DateTime.UtcNow,
                CreatedByIp = context?.GetClientIp(),
                UserAgent = context?.GetClientUserAgent(),
            }, cancellationToken);

            var roles = await _userRepository.GetRoleCodesAsync(user.Id, cancellationToken);
            var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user, roles);
            var profile = await BuildProfileAsync(user, cancellationToken);
            var result = new TokenResultDto
            {
                AccessToken = accessToken,
                AccessTokenExpiresAt = accessExpiresAt,
                RefreshToken = raw,
                RefreshTokenExpiresAt = expiresAt,
                User = profile,
            };

            // 重试元信息已在条件更新时随旧令牌落库，这里无需额外缓存
            await transaction.CommitAsync(cancellationToken);
            committed = true;

            return result;
        }
        catch
        {
            // 未提交的事务统一回滚，已提交的复用处置不再回滚
            if (!committed)
            {
                await transaction.RollbackAsync(CancellationToken.None);
            }

            throw;
        }
    }

    // 退出登录：提升令牌版本并撤销全部刷新令牌，使已签发的访问令牌立即失效
    public async Task LogoutAsync(long userId, string? refreshToken, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            _ = await _userRepository.LockUserRowAsync(userId, cancellationToken)
                ?? throw BusinessException.Unauthorized("用户不存在或登录状态已失效");

            var user = await _userRepository.FindByIdAsync(userId, true, cancellationToken)
                ?? throw BusinessException.Unauthorized("用户不存在或登录状态已失效");

            // TokenVersion 变化后，旧访问令牌会在下一次请求校验时被拒绝
            user.TokenVersion++;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.SaveChangesAsync(cancellationToken);
            await _userRepository.RevokeAllRefreshTokensAsync(userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(userId, user.Username, "LOGOUT", "Auth", "User", userId.ToString(), "退出登录并使全部令牌失效");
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

    // 修改密码：校验原密码后重新哈希，并让全部令牌失效
    public async Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        await using var transaction = await _userRepository.BeginTransactionAsync(cancellationToken);
        var committed = false;
        try
        {
            // 与登录共用用户行锁：改密完成前，旧密码登录不能写入新的刷新令牌
            _ = await _userRepository.LockUserRowAsync(userId, cancellationToken)
                ?? throw new BusinessException("用户不存在", ResponseCode.UserNotFound);

            var user = await _userRepository.FindByIdAsync(userId, true, cancellationToken)
                ?? throw new BusinessException("用户不存在", ResponseCode.UserNotFound);

            var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword);
            if (verifyResult == PasswordVerificationResult.Failed)
            {
                await _auditService.FailAsync(user.Id, user.Username, "CHANGE_PASSWORD", "Auth", "User", user.Id.ToString(), "原密码错误", "PASSWORD_INVALID");
                throw new BusinessException("当前密码不正确", ResponseCode.InvalidCredentials);
            }

            ValidatePassword(request.NewPassword, request.ConfirmPassword);

            if (request.NewPassword == request.CurrentPassword)
            {
                throw new BusinessException("新密码不能与当前密码相同");
            }

            user.PasswordHash = _passwordHasher.HashPassword(user, request.NewPassword);
            user.TokenVersion++;
            user.UpdatedAt = DateTime.UtcNow;
            await _userRepository.SaveChangesAsync(cancellationToken);
            await _userRepository.RevokeAllRefreshTokensAsync(userId, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            committed = true;

            await _auditService.SuccessAsync(user.Id, user.Username, "CHANGE_PASSWORD", "Auth", "User", user.Id.ToString(), "修改密码并让全部令牌失效");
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

    // 查询当前用户资料与关联主体
    public async Task<UserProfileDto> GetProfileAsync(long userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.FindByIdAsync(userId, false, cancellationToken)
            ?? throw new BusinessException("用户不存在", ResponseCode.UserNotFound);

        return await BuildProfileAsync(user, cancellationToken);
    }

    // 签发访问令牌与刷新令牌，并把刷新令牌哈希落库
    private async Task<TokenResultDto> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var roles = await _userRepository.GetRoleCodesAsync(user.Id, cancellationToken);
        var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user, roles);
        var (raw, hash, expiresAt) = _tokenService.CreateRefreshToken();

        var context = _httpContextAccessor.HttpContext;
        await _userRepository.AddRefreshTokenAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAt = expiresAt,
            CreatedAt = DateTime.UtcNow,
            CreatedByIp = context?.GetClientIp(),
            UserAgent = context?.GetClientUserAgent(),
        }, cancellationToken);

        return new TokenResultDto
        {
            AccessToken = accessToken,
            AccessTokenExpiresAt = accessExpiresAt,
            RefreshToken = raw,
            RefreshTokenExpiresAt = expiresAt,
            User = await BuildProfileAsync(user, cancellationToken),
        };
    }

    // 组装用户资料，包含角色与主体审核状态
    private async Task<UserProfileDto> BuildProfileAsync(User user, CancellationToken cancellationToken)
    {
        var roles = await _userRepository.GetRoleCodesAsync(user.Id, cancellationToken);
        var subject = await _subjectRepository.FindByUserIdAsync(user.Id, false, cancellationToken);

        return new UserProfileDto
        {
            Id = user.Id,
            Username = user.Username,
            RealName = user.RealName,
            Status = user.Status,
            StatusText = EnumText.UserStatus(user.Status),
            Roles = roles,
            Subject = subject == null ? null : new SubjectBriefDto
            {
                Id = subject.Id,
                Name = subject.Name,
                SubjectType = subject.SubjectType,
                SubjectTypeText = EnumText.SubjectType(subject.SubjectType),
                AuditStatus = subject.AuditStatus,
                AuditStatusText = EnumText.SubjectAuditStatus(subject.AuditStatus),
            },
        };
    }

    // 校验用户名格式并去除首尾空格
    private static string NormalizeUsername(string? username)
    {
        var value = (username ?? string.Empty).Trim();
        if (!UsernameRegex.IsMatch(value))
        {
            throw new BusinessException("用户名只能包含字母、数字与下划线，长度 3~50 个字符");
        }

        return value;
    }

    // 校验密码强度与两次输入一致性
    private static void ValidatePassword(string? password, string? confirmPassword)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8 || password.Length > 128)
        {
            throw new BusinessException("密码长度需在 8~128 个字符之间");
        }

        if (password != confirmPassword)
        {
            throw new BusinessException("两次输入的密码不一致");
        }

        var hasLetter = password.Any(char.IsLetter);
        var hasDigit = password.Any(char.IsDigit);
        if (!hasLetter || !hasDigit)
        {
            throw new BusinessException("密码必须同时包含字母与数字");
        }
    }

    // 安全重试查询结果：命中、未命中或旧令牌的后继已被正常轮换
    private enum RetryLookupStatus
    {
        Miss,
        Hit,
        Rotated,
    }

    // 从数据库读取安全重试状态，窗口跨重启、缓存驱逐仍然有效
    private async Task<(RetryLookupStatus Status, TokenResultDto? Result)> TryGetDatabaseRetryAsync(
        RefreshToken tracked, User user, string? requestId, CancellationToken cancellationToken)
    {
        if (_securityOptions.RefreshRetrySeconds <= 0 || string.IsNullOrWhiteSpace(requestId))
        {
            return (RetryLookupStatus.Miss, null);
        }

        var normalizedRequestId = requestId.Trim();
        if (tracked.RetryExpiresAt == null ||
            tracked.RetryExpiresAt <= DateTime.UtcNow ||
            tracked.RetryTokenVersion != user.TokenVersion ||
            !string.Equals(tracked.RetryRequestId, normalizedRequestId, StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(tracked.ReplacementTokenCipher) ||
            string.IsNullOrWhiteSpace(tracked.ReplacedByTokenHash))
        {
            return (RetryLookupStatus.Miss, null);
        }

        var successor = await _userRepository.FindRefreshTokenAsync(tracked.ReplacedByTokenHash, false, cancellationToken);
        if (successor == null || successor.UserId != user.Id)
        {
            return (RetryLookupStatus.Miss, null);
        }

        if (successor.RevokedAt.HasValue)
        {
            // 后继令牌若已由正常轮换替换，迟到重试不能撤销当前有效令牌
            return string.IsNullOrWhiteSpace(successor.ReplacedByTokenHash)
                ? (RetryLookupStatus.Miss, null)
                : (RetryLookupStatus.Rotated, null);
        }

        if (successor.ExpiresAt <= DateTime.UtcNow)
        {
            return (RetryLookupStatus.Miss, null);
        }

        string raw;
        try
        {
            raw = _retryProtector.Unprotect(tracked.ReplacementTokenCipher);
        }
        catch (CryptographicException)
        {
            // 密钥不可用时不能返回已失效的旧结果，也不能错误撤销当前令牌
            return (RetryLookupStatus.Rotated, null);
        }

        var roles = await _userRepository.GetRoleCodesAsync(user.Id, cancellationToken);
        var (accessToken, accessExpiresAt) = _tokenService.CreateAccessToken(user, roles);
        var profile = await BuildProfileAsync(user, cancellationToken);

        return (RetryLookupStatus.Hit, new TokenResultDto
        {
            AccessToken = accessToken,
            AccessTokenExpiresAt = accessExpiresAt,
            RefreshToken = raw,
            RefreshTokenExpiresAt = successor.ExpiresAt,
            User = profile,
        });
    }

    // 可选字段做去空格与空值规范化
    private static string? NormalizeOptional(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

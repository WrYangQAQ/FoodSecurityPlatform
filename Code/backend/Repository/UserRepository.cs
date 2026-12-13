using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FSSystem.Repository
{
    // 用户与刷新令牌仓储
    public class UserRepository : RepositoryBase
    {
        public UserRepository(FoodSecurityDbContext dbContext) : base(dbContext) { }

        // 根据用户名判断用户是否存在
        public Task<bool> ExistsByUsernameAsync(string username, CancellationToken cancellationToken = default)
        {
            return Db.Users.AsNoTracking().AnyAsync(u => u.Username == username, cancellationToken);
        }

        // 按用户名查询用户，可选择是否跟踪变更
        public Task<User?> FindByUsernameAsync(string username, bool tracking = false, CancellationToken cancellationToken = default)
        {
            var query = Db.Users.AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return query.FirstOrDefaultAsync(u => u.Username == username, cancellationToken);
        }

        // 按用户 Id 查询用户，可选择是否跟踪变更
        public Task<User?> FindByIdAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
        {
            var query = Db.Users.AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return query.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        }

        // 查询用户绑定的角色实体集合
        public Task<List<Role>> GetRolesAsync(long userId, CancellationToken cancellationToken = default)
        {
            return Db.UserRoles.AsNoTracking()
                .Where(link => link.UserId == userId)
                .Join(Db.Roles.AsNoTracking(), link => link.RoleId, role => role.Id, (link, role) => role)
                .ToListAsync(cancellationToken);
        }

        // 查询用户绑定的角色编码集合
        public async Task<string[]> GetRoleCodesAsync(long userId, CancellationToken cancellationToken = default)
        {
            var roles = await GetRolesAsync(userId, cancellationToken);
            return roles.Select(role => role.Code).ToArray();
        }

        // 校验用户名后在同一事务中创建用户并绑定角色，返回新用户 Id
        public async Task<long> AddUserWithRoleAsync(User user, string roleCode, CancellationToken cancellationToken = default)
        {
            return await AddUserWithRolesAsync(user, [roleCode], cancellationToken);
        }

        // 校验角色编码后在同一事务中创建用户并绑定多个角色
        public async Task<long> AddUserWithRolesAsync(User user, IReadOnlyCollection<string> roleCodes, CancellationToken cancellationToken = default)
        {
            // 按编码查询角色，仅读取不跟踪
            var roles = await Db.Roles.AsNoTracking()
                .Where(role => roleCodes.Contains(role.Code))
                .ToListAsync(cancellationToken);

            // 角色缺失通常意味着种子数据未初始化，直接抛出配置异常
            if (roles.Count != roleCodes.Distinct().Count())
            {
                var missing = string.Join(',', roleCodes.Except(roles.Select(role => role.Code)));
                throw new InvalidOperationException($"系统配置异常：未找到角色 {missing}，请检查种子数据");
            }

            // 统一设置创建/更新时间，并重置失败登录次数
            var now = DateTime.UtcNow;
            user.CreatedAt = now;
            user.UpdatedAt = now;
            user.FailedLoginCount = 0;
            user.TokenVersion = user.TokenVersion == 0 ? 1 : user.TokenVersion;

            // 开启事务，保证用户与角色关联同时成功或同时回滚
            await using var transaction = await Db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                // 先插入用户以获取自增 Id
                Db.Users.Add(user);
                await Db.SaveChangesAsync(cancellationToken);

                // 用刚生成的用户 Id 建立用户角色关联
                foreach (var role in roles)
                {
                    Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
                }

                await Db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
                return user.Id;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // 唯一约束冲突时回滚并清理跟踪，避免脏实体影响后续操作
                await transaction.RollbackAsync(cancellationToken);
                Db.ChangeTracker.Clear();

                throw new BusinessException("用户名已被占用", FSSystem.Enum.ResponseCode.UserNameAlreadyExists);
            }
            catch
            {
                // 非唯一约束类异常统一回滚后原样抛出
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        // 在同一事务中创建生产经营账号与其主体档案，任一失败则整体回滚
        public async Task<long> AddUserWithSubjectAsync(User user, string roleCode, Entity.Subject subject, CancellationToken cancellationToken = default)
        {
            var role = await Db.Roles.AsNoTracking().FirstOrDefaultAsync(item => item.Code == roleCode, cancellationToken)
                ?? throw new InvalidOperationException($"系统配置异常：未找到 Code = {roleCode} 的角色，请检查种子数据");

            var now = DateTime.UtcNow;
            user.CreatedAt = now;
            user.UpdatedAt = now;
            user.FailedLoginCount = 0;
            user.TokenVersion = 1;
            subject.CreatedAt = now;

            await using var transaction = await Db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                Db.Users.Add(user);
                await Db.SaveChangesAsync(cancellationToken);

                Db.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id });
                subject.UserId = user.Id;
                Db.Subjects.Add(subject);
                await Db.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
                return user.Id;
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                await transaction.RollbackAsync(cancellationToken);
                Db.ChangeTracker.Clear();
                throw new BusinessException("用户名已被占用", FSSystem.Enum.ResponseCode.UserNameAlreadyExists);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        // 覆盖用户角色集合，先删除旧关联再写入新关联
        public async Task AssignRolesAsync(long userId, IReadOnlyCollection<string> roleCodes, CancellationToken cancellationToken = default)
        {
            var distinctCodes = roleCodes.Distinct().ToArray();
            var roles = await Db.Roles.AsNoTracking()
                .Where(role => distinctCodes.Contains(role.Code))
                .ToListAsync(cancellationToken);

            if (roles.Count != distinctCodes.Length)
            {
                throw new BusinessException("存在无效的角色编码");
            }

            var existing = await Db.UserRoles.Where(link => link.UserId == userId).ToListAsync(cancellationToken);
            Db.UserRoles.RemoveRange(existing);
            foreach (var role in roles)
            {
                Db.UserRoles.Add(new UserRole { UserId = userId, RoleId = role.Id });
            }

            await Db.SaveChangesAsync(cancellationToken);
        }

        // 批量查询用户展示名称，供公开溯源在同一快照内补齐操作人名称
        public async Task<Dictionary<long, string>> ListDisplayNamesAsync(IReadOnlyCollection<long> userIds, CancellationToken cancellationToken = default)
        {
            if (userIds.Count == 0)
            {
                return new Dictionary<long, string>();
            }

            return await Db.Users.AsNoTracking()
                .Where(user => userIds.Contains(user.Id))
                .Select(user => new { user.Id, Name = user.RealName ?? user.Username })
                .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        }

        // 按刷新令牌哈希查询令牌记录
        public Task<RefreshToken?> FindRefreshTokenAsync(string tokenHash, bool tracking = false, CancellationToken cancellationToken = default)
        {
            var query = Db.RefreshTokens.AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return query.FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);
        }

        // 在事务内对用户行加更新锁，串行化同一账号的刷新令牌轮换
        public Task<User?> LockUserRowAsync(long userId, CancellationToken cancellationToken = default)
        {
            return Db.Users
                .FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {userId}")
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken);
        }

        // 仅当令牌尚未撤销时执行条件更新，返回是否由本次调用完成撤销
        public async Task<bool> TryRevokeRefreshTokenAsync(long id, string? replacedByHash, string? retryRequestId,
            DateTime? retryExpiresAt, int? retryTokenVersion, string? replacementTokenCipher, CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            var affected = await Db.RefreshTokens
                .Where(token => token.Id == id && token.RevokedAt == null)
                .ExecuteUpdateAsync(setter => setter
                    .SetProperty(token => token.RevokedAt, now)
                    .SetProperty(token => token.ReplacedByTokenHash, replacedByHash)
                    .SetProperty(token => token.RetryRequestId, retryRequestId)
                    .SetProperty(token => token.RetryExpiresAt, retryExpiresAt)
                    .SetProperty(token => token.RetryTokenVersion, retryTokenVersion)
                    .SetProperty(token => token.ReplacementTokenCipher, replacementTokenCipher), cancellationToken);

            return affected == 1;
        }

        // 清理已过安全重试窗口的元信息，保留令牌本身
        public async Task<int> ClearExpiredRefreshRetryStateAsync(DateTime now, CancellationToken cancellationToken = default)
        {
            return await Db.RefreshTokens
                .Where(token => token.RetryExpiresAt != null && token.RetryExpiresAt < now)
                .ExecuteUpdateAsync(setter => setter
                    .SetProperty(token => token.RetryRequestId, (string?)null)
                    .SetProperty(token => token.RetryExpiresAt, (DateTime?)null)
                    .SetProperty(token => token.RetryTokenVersion, (int?)null)
                    .SetProperty(token => token.ReplacementTokenCipher, (string?)null), cancellationToken);
        }

        // 按刷新令牌主键查询令牌记录
        public Task<RefreshToken?> FindRefreshTokenByIdAsync(long id, bool tracking = false, CancellationToken cancellationToken = default)
        {
            var query = Db.RefreshTokens.AsQueryable();
            if (!tracking)
            {
                query = query.AsNoTracking();
            }

            return query.FirstOrDefaultAsync(token => token.Id == id, cancellationToken);
        }

        // 写入新的刷新令牌记录
        public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken cancellationToken = default)
        {
            Db.RefreshTokens.Add(token);
            await Db.SaveChangesAsync(cancellationToken);
        }

        // 撤销指定用户的全部有效刷新令牌
        public async Task RevokeAllRefreshTokensAsync(long userId, CancellationToken cancellationToken = default)
        {
            var now = DateTime.UtcNow;
            await Db.RefreshTokens
                .Where(token => token.UserId == userId && token.RevokedAt == null)
                .ExecuteUpdateAsync(setter => setter.SetProperty(token => token.RevokedAt, now), cancellationToken);
        }

        // 撤销单个刷新令牌并记录轮换后的新令牌哈希
        public async Task RevokeRefreshTokenAsync(RefreshToken token, string? replacedByHash, CancellationToken cancellationToken = default)
        {
            token.RevokedAt = DateTime.UtcNow;
            token.ReplacedByTokenHash = replacedByHash;
            Db.RefreshTokens.Update(token);
            await Db.SaveChangesAsync(cancellationToken);
        }

        // 分页查询用户列表，支持关键字、角色与状态筛选
        public async Task<(List<User> Users, int Total)> ListAsync(UserAdminQuery query, CancellationToken cancellationToken = default)
        {
            query.Normalize();
            var source = Db.Users.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(query.Keyword))
            {
                var keyword = query.Keyword.Trim();
                source = source.Where(user => user.Username.Contains(keyword) || (user.RealName != null && user.RealName.Contains(keyword)));
            }

            if (query.Status.HasValue)
            {
                source = source.Where(user => user.Status == query.Status.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Role))
            {
                var role = query.Role.Trim();
                source = source.Where(user => Db.UserRoles.Any(link => link.UserId == user.Id &&
                    Db.Roles.Any(item => item.Id == link.RoleId && item.Code == role)));
            }

            var total = await source.CountAsync(cancellationToken);
            var users = await source.OrderByDescending(user => user.Id)
                .Skip((query.PageIndex - 1) * query.PageSize)
                .Take(query.PageSize)
                .ToListAsync(cancellationToken);

            return (users, total);
        }

        // 判断数据库异常是否为唯一约束冲突
        private static bool IsUniqueViolation(DbUpdateException ex)
        {
            return ex.InnerException is SqlException sql && (sql.Number == 2601 || sql.Number == 2627);
        }
    }
}

using FSSystem.Config;
using FSSystem.Entity;
using FSSystem.Enums;
using FSSystem.Helper;
using FSSystem.Repository;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FSSystem.Config;

// 启动数据初始化：补齐角色、分类与演示账号，重复执行不会产生重复数据
public class DatabaseSeeder
{
    // 当前启动作用域的服务提供者
    private readonly IServiceProvider _services;

    public DatabaseSeeder(IServiceProvider services)
    {
        _services = services;
    }

    // 执行初始化并输出演示账号信息，密码只从用户机密或环境变量读取
    public async Task SeedAsync()
    {
        var dbContext = _services.GetRequiredService<FoodSecurityDbContext>();
        var userRepository = _services.GetRequiredService<UserRepository>();
        var passwordHasher = _services.GetRequiredService<IPasswordHasher<User>>();
        var seedOptions = _services.GetRequiredService<IOptions<SeedOptions>>().Value;
        var logger = _services.GetRequiredService<ILogger<DatabaseSeeder>>();

        await EnsureRolesAsync(dbContext);
        await EnsureCategoriesAsync(dbContext);

        // 未提供密码时只初始化字典数据，绝不创建空密码账号
        if (string.IsNullOrWhiteSpace(seedOptions.AdminPassword) || string.IsNullOrWhiteSpace(seedOptions.DemoPassword))
        {
            logger.LogWarning("未配置 Seed:AdminPassword 或 Seed:DemoPassword，已跳过演示账号初始化");
            return;
        }

        // 管理员账号
        await EnsureUserAsync(userRepository, passwordHasher, "admin", seedOptions.AdminPassword, "系统管理员", RoleCodes.Admin, null);
        await EnsureUserAsync(userRepository, passwordHasher, "regulator1", seedOptions.DemoPassword, "监管员张工", RoleCodes.Regulator, null);
        await EnsureUserAsync(userRepository, passwordHasher, "consumer1", seedOptions.DemoPassword, "消费者小李", RoleCodes.Consumer, null);

        await EnsureUserAsync(userRepository, passwordHasher, "farmer1", seedOptions.DemoPassword, "农场主老王", RoleCodes.Farmer,
            new Subject { SubjectType = SubjectType.Farmer, Name = "绿源家庭农场", LicenseNo = "DEMO-0001", Address = "示例地址1", ContactPhone = "00000000001", AuditStatus = SubjectAuditStatus.Approved });

        await EnsureUserAsync(userRepository, passwordHasher, "enterprise1", seedOptions.DemoPassword, "加工厂负责人", RoleCodes.Enterprise,
            new Subject { SubjectType = SubjectType.Enterprise, Name = "鲜达食品加工有限公司", LicenseNo = "DEMO-0002", Address = "示例地址2", ContactPhone = "00000000002", AuditStatus = SubjectAuditStatus.Approved });

        await EnsureUserAsync(userRepository, passwordHasher, "inspector1", seedOptions.DemoPassword, "检测中心赵工", RoleCodes.Inspector,
            new Subject { SubjectType = SubjectType.InspectionAgency, Name = "市食品质量检测中心", LicenseNo = "DEMO-0003", Address = "示例地址3", ContactPhone = "00000000003", AuditStatus = SubjectAuditStatus.Approved });

        // 仅在显式开启时轮换已有账号密码，完成后应把开关关掉
        if (seedOptions.ResetExistingPasswords)
        {
            await ResetExistingPasswordsAsync(userRepository, passwordHasher, logger,
            [
                ("admin", seedOptions.AdminPassword),
                ("regulator1", seedOptions.DemoPassword),
                ("consumer1", seedOptions.DemoPassword),
                ("farmer1", seedOptions.DemoPassword),
                ("enterprise1", seedOptions.DemoPassword),
                ("inspector1", seedOptions.DemoPassword),
            ]);
        }

        logger.LogInformation("演示数据初始化完成：账号 admin / farmer1 / enterprise1 / inspector1 / regulator1 / consumer1，密码来自用户机密或环境变量");
    }

    // 把已存在演示账号的密码轮换为配置值，并让旧令牌全部失效
    private static async Task ResetExistingPasswordsAsync(UserRepository userRepository, IPasswordHasher<User> passwordHasher,
        ILogger logger, IReadOnlyCollection<(string Username, string Password)> accounts)
    {
        var resetCount = 0;

        foreach (var (username, password) in accounts)
        {
            var user = await userRepository.FindByUsernameAsync(username, true);
            if (user == null)
            {
                continue;
            }

            // 密码已经匹配时不做无意义的重写
            var verifyResult = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
            if (verifyResult != PasswordVerificationResult.Failed)
            {
                continue;
            }

            user.PasswordHash = passwordHasher.HashPassword(user, password);
            user.TokenVersion++;
            user.FailedLoginCount = 0;
            user.LockoutEnd = null;
            user.UpdatedAt = DateTime.UtcNow;
            await userRepository.SaveChangesAsync();
            await userRepository.RevokeAllRefreshTokensAsync(user.Id);
            resetCount++;
        }

        if (resetCount > 0)
        {
            logger.LogInformation("已轮换 {Count} 个演示账号的密码，旧令牌与刷新令牌全部失效", resetCount);
        }
    }

    // 补齐角色字典，已存在时跳过
    private static async Task EnsureRolesAsync(FoodSecurityDbContext dbContext)
    {
        var seeds = new[]
        {
            new Role { Id = 1, Code = RoleCodes.Farmer, Name = "农户" },
            new Role { Id = 2, Code = RoleCodes.Enterprise, Name = "企业" },
            new Role { Id = 3, Code = RoleCodes.Inspector, Name = "检测机构" },
            new Role { Id = 4, Code = RoleCodes.Regulator, Name = "监管人员" },
            new Role { Id = 5, Code = RoleCodes.Consumer, Name = "消费者" },
            new Role { Id = 6, Code = RoleCodes.Admin, Name = "管理员" },
        };

        var existingCodes = await dbContext.Roles.AsNoTracking().Select(role => role.Code).ToListAsync();
        foreach (var role in seeds.Where(role => !existingCodes.Contains(role.Code)))
        {
            dbContext.Roles.Add(role);
        }

        await dbContext.SaveChangesAsync();
    }

    // 补齐产品分类字典，已存在时跳过
    private static async Task EnsureCategoriesAsync(FoodSecurityDbContext dbContext)
    {
        var seeds = new[]
        {
            new ProductCategory { Id = 1, Code = "VEG", Name = "蔬菜" },
            new ProductCategory { Id = 2, Code = "FRUIT", Name = "水果" },
            new ProductCategory { Id = 3, Code = "MEAT", Name = "畜禽" },
            new ProductCategory { Id = 4, Code = "FISH", Name = "水产" },
            new ProductCategory { Id = 5, Code = "GRAIN", Name = "粮油" },
        };

        var existingCodes = await dbContext.ProductCategories.AsNoTracking().Select(category => category.Code).ToListAsync();
        foreach (var category in seeds.Where(category => !existingCodes.Contains(category.Code)))
        {
            dbContext.ProductCategories.Add(category);
        }

        await dbContext.SaveChangesAsync();
    }

    // 创建账号，可按需同时创建已审核通过的主体档案
    private static async Task EnsureUserAsync(UserRepository userRepository, IPasswordHasher<User> passwordHasher,
        string username, string password, string realName, string roleCode, Subject? subject)
    {
        if (await userRepository.ExistsByUsernameAsync(username))
        {
            return;
        }

        var user = new User
        {
            Username = username,
            RealName = realName,
            Status = UserStatus.Active,
            TokenVersion = 1,
        };

        user.PasswordHash = passwordHasher.HashPassword(user, password);

        if (subject == null)
        {
            await userRepository.AddUserWithRolesAsync(user, [roleCode]);
        }
        else
        {
            subject.AuditedAt = DateTime.UtcNow;
            subject.AuditRemark = "演示数据默认审核通过";
            await userRepository.AddUserWithSubjectAsync(user, roleCode, subject);
        }
    }
}

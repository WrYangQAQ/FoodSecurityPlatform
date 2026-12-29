using System.Net;
using System.Text;
using System.Text.Json;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Entity;
using FSSystem.Enum;
using FSSystem.Enums;
using FSSystem.Helper;
using FSSystem.Repository;
using FSSystem.Service;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// 绑定配置节，缺失的配置项使用类默认值
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<SecurityOptions>(builder.Configuration.GetSection("Security"));
// 溯源二维码必须指向消费者可访问的前端地址，生产环境拒绝环回地址
builder.Services.AddOptions<SecurityOptions>()
    .Bind(builder.Configuration.GetSection("Security"))
    .Validate(options => IsPublicTraceBaseUrl(options.PublicBaseUrl, builder.Environment.IsDevelopment()),
        "Security:PublicBaseUrl 必须配置为消费者可访问的 http(s) 前端溯源地址，生产环境不能使用 localhost 或环回地址")
    .ValidateOnStart();
builder.Services.Configure<FileStorageOptions>(builder.Configuration.GetSection("FileStorage"));
builder.Services.Configure<BackupOptions>(builder.Configuration.GetSection("Backup"));
builder.Services.Configure<SeedOptions>(builder.Configuration.GetSection("Seed"));
builder.Services.Configure<StatisticsOptions>(builder.Configuration.GetSection("Statistics"));

// 转发头只信任显式配置的反向代理，直接访问时忽略客户端伪造的 X-Forwarded-For
var trustedProxies = builder.Configuration.GetSection("Security:TrustedProxies").Get<string[]>() ?? [];
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    foreach (var proxy in trustedProxies)
    {
        if (IPAddress.TryParse(proxy, out var address))
        {
            options.KnownProxies.Add(address);
        }
    }
});

// 数据库连接串只能来自环境变量或用户机密，配置文件不保存凭据
var connectionString = builder.Configuration.GetConnectionString("FoodSecurityDB");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "未配置数据库连接字符串。请使用用户机密（dotnet user-secrets set \"ConnectionStrings:FoodSecurityDB\" \"...\"）或环境变量 ConnectionStrings__FoodSecurityDB 提供");
}

// 数据库上下文，全部查询通过 EF 参数化执行
builder.Services.AddDbContext<FoodSecurityDbContext>(options =>
    options.UseSqlServer(connectionString));

// 控制器与统一模型校验响应
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            // 取第一条校验错误返回，避免泄露完整内部结构
            var message = context.ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "请求参数不合法" : error.ErrorMessage)
                .FirstOrDefault() ?? "请求参数不合法";

            return new BadRequestObjectResult(new ApiResponse(false, message, null, ResponseCode.InvalidParameter));
        };
    })
    .AddJsonOptions(options =>
    {
        // 输出使用驼峰命名，保持前端字段习惯
        options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
        // 数据库 datetime2 不带时区，接口统一输出带 Z 的 UTC
        options.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
    });

// 仓储与业务服务
builder.Services.AddScoped<UserRepository>();
builder.Services.AddScoped<SubjectRepository>();
builder.Services.AddScoped<ProductRepository>();
builder.Services.AddScoped<BatchRepository>();
builder.Services.AddScoped<StageRecordRepository>();
builder.Services.AddScoped<HashChainRepository>();
builder.Services.AddScoped<TraceCodeRepository>();
builder.Services.AddScoped<InspectionRepository>();
builder.Services.AddScoped<RecallRepository>();
builder.Services.AddScoped<AuditRepository>();
builder.Services.AddScoped<BackupRepository>();
builder.Services.AddScoped<BackupDataRepository>();
builder.Services.AddScoped<StatisticsRepository>();

builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddMemoryCache(options => options.SizeLimit = 10_000);

// Data Protection 密钥环显式持久化，重启或替换实例后仍能解密安全重试状态
var keyPathSetting = builder.Configuration["Security:DataProtectionKeyPath"];
var dataProtectionKeyPath = string.IsNullOrWhiteSpace(keyPathSetting)
    ? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")
    : Path.IsPathRooted(keyPathSetting)
        ? keyPathSetting
        : Path.Combine(builder.Environment.ContentRootPath, keyPathSetting);
Directory.CreateDirectory(dataProtectionKeyPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeyPath))
    .SetApplicationName("FSSystem");
builder.Services.AddHostedService<RefreshRetryCleanupService>();
builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<CaptchaService>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<FileStorageService>();
builder.Services.AddScoped<HashChainService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<SubjectService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<BatchService>();
builder.Services.AddScoped<StageRecordService>();
builder.Services.AddScoped<TraceService>();
builder.Services.AddScoped<InspectionService>();
builder.Services.AddScoped<RecallService>();
builder.Services.AddScoped<StatisticsService>();
builder.Services.AddScoped<SystemService>();
builder.Services.AddScoped<BackupService>();

// JWT 认证：校验签名、有效期、账号状态与令牌版本
var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey 未配置或长度不足 32 个字符。请使用用户机密（dotnet user-secrets set \"Jwt:SigningKey\" \"...\"）或环境变量 Jwt__SigningKey 提供");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "name",
            RoleClaimType = "role",
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                // 每次请求核对账号状态与令牌版本，支持改密、禁用后立即失效
                var userIdValue = context.Principal?.FindFirst("sub")?.Value;
                var tokenVersionValue = context.Principal?.FindFirst("tokenVersion")?.Value;
                if (!long.TryParse(userIdValue, out var userId) || !int.TryParse(tokenVersionValue, out var tokenVersion))
                {
                    context.Fail("令牌内容不完整");
                    return;
                }

                var dbContext = context.HttpContext.RequestServices.GetRequiredService<FoodSecurityDbContext>();
                var user = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(item => item.Id == userId);
                if (user == null)
                {
                    context.Fail("用户不存在");
                    return;
                }

                if (user.Status is UserStatus.Disabled or UserStatus.Locked)
                {
                    context.Fail("账号状态异常");
                    return;
                }

                if (user.TokenVersion != tokenVersion)
                {
                    context.Fail("登录状态已失效，请重新登录");
                }
            },
            OnChallenge = async context =>
            {
                // 统一未认证响应格式，避免默认空响应体
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(new ApiResponse(false, "未登录或登录状态已失效", null, ResponseCode.Unauthorized));
            },
            OnForbidden = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                await context.Response.WriteAsJsonAsync(new ApiResponse(false, "没有访问该资源的权限", null, ResponseCode.Forbidden));
            },
        };
    });

builder.Services.AddAuthorization();

// 跨域策略：优先使用配置的来源，未配置时仅用于课程演示放行全部来源
var allowedOrigins = builder.Configuration.GetSection("Security:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
        else
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
    });
});

// 登录等敏感接口限流，降低暴力破解风险
var authRateLimit = builder.Configuration.GetValue<int?>("Security:AuthRateLimitPerMinute") ?? 20;
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, authRateLimit),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

    // 限流拒绝时同样返回统一 JSON 结构
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        await context.HttpContext.Response.WriteAsJsonAsync(
            new ApiResponse(false, "请求过于频繁，请稍后再试", null, ResponseCode.TooManyVerifyCode), cancellationToken);
    };
});

// 上传大小限制，配合业务层的类型与内容校验
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 15 * 1024 * 1024);
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 12 * 1024 * 1024;
    options.ValueLengthLimit = 100000;
});

var app = builder.Build();

// 全局异常处理与安全响应头
app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

// 按可信代理配置处理转发头，开发与生产环境都生效；后续限流与审计使用改写后的地址
app.UseForwardedHeaders();

// 生产环境强制 HTTPS，开发环境使用 HTTP 便于联调
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// 启动时初始化基础数据，失败不影响应用启动
var seedOptions = builder.Configuration.GetSection("Seed").Get<SeedOptions>() ?? new SeedOptions();
if (seedOptions.Enabled)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var seeder = new DatabaseSeeder(scope.ServiceProvider);
        await seeder.SeedAsync();
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "初始化演示数据失败，请确认数据库已执行迁移");
    }
}

app.Run();

// 校验公开溯源地址：必须是 http(s)，生产环境不能使用 localhost 或环回地址
static bool IsPublicTraceBaseUrl(string? value, bool allowLoopback)
{
    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
    {
        return false;
    }

    if (allowLoopback)
    {
        return true;
    }

    if (string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    return !IPAddress.TryParse(uri.Host, out var address) || !IPAddress.IsLoopback(address);
}

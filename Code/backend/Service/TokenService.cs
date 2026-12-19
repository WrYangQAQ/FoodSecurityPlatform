using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FSSystem.Config;
using FSSystem.Entity;
using FSSystem.Helper;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FSSystem.Service;

// 令牌服务：生成 JWT 访问令牌与随机刷新令牌
public class TokenService
{
    // JWT 配置
    private readonly JwtOptions _options;

    // 对称签名密钥
    private readonly SymmetricSecurityKey _signingKey;

    public TokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;

        // 密钥必须足够长，缺失时直接报错避免签发不可信令牌
        if (string.IsNullOrWhiteSpace(_options.SigningKey) || _options.SigningKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey 未配置或长度不足 32 个字符");
        }

        _signingKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_options.SigningKey));
    }

    // 生成访问令牌，载荷包含用户 Id、用户名、令牌版本与角色
    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user, IReadOnlyCollection<string> roles)
    {
        var now = DateTime.UtcNow;
        var expiresAt = now.AddMinutes(Math.Max(1, _options.AccessTokenMinutes));

        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString(CultureInfo.InvariantCulture)),
            new("name", user.Username),
            new("tokenVersion", user.TokenVersion.ToString(CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
        };

        foreach (var role in roles.Distinct(StringComparer.Ordinal))
        {
            claims.Add(new Claim("role", role));
        }

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256));

        var handler = new JwtSecurityTokenHandler();
        return (handler.WriteToken(token), expiresAt);
    }

    // 生成刷新令牌，返回明文、库中保存的哈希与过期时间
    public (string Raw, string Hash, DateTime ExpiresAt) CreateRefreshToken()
    {
        var raw = HashHelper.CreateRandomToken(64);
        var hash = HashHelper.Sha256Hex(raw);
        var expiresAt = DateTime.UtcNow.AddDays(Math.Max(1, _options.RefreshTokenDays));
        return (raw, hash, expiresAt);
    }

    // 计算刷新令牌的哈希，用于按令牌查找记录
    public static string HashRefreshToken(string rawToken)
    {
        return HashHelper.Sha256Hex(rawToken);
    }
}

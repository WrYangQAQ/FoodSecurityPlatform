using System.Security.Cryptography;
using System.Text;
using FSSystem.Config;
using FSSystem.DTO;
using FSSystem.Helper;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace FSSystem.Service;

// 图形验证码服务：内存缓存保存一次性验证码，超时自动失效
public class CaptchaService
{
    // 验证码缓存
    private readonly IMemoryCache _cache;

    // 安全策略配置
    private readonly SecurityOptions _options;

    // 验证码字符集，去掉容易混淆的 0、O、1、I
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // 验证码消费锁，保证“读取并删除”是原子操作
    private readonly object _consumeLock = new();

    public CaptchaService(IMemoryCache cache, IOptions<SecurityOptions> options)
    {
        _cache = cache;
        _options = options.Value;
    }

    // 生成新的验证码并返回 SVG 图片
    public CaptchaResponse Generate()
    {
        var code = new StringBuilder(4);
        for (var index = 0; index < 4; index++)
        {
            code.Append(Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]);
        }

        var captchaId = HashHelper.CreateRandomHex(16);
        var text = code.ToString();

        _cache.Set(BuildKey(captchaId), text, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Math.Max(60, _options.CaptchaSeconds)),
            Size = 1,
        });

        return new CaptchaResponse
        {
            CaptchaId = captchaId,
            Image = BuildSvgDataUrl(text),
            ExpiresIn = Math.Max(60, _options.CaptchaSeconds),
        };
    }

    // 校验并立即删除验证码，保证一次性使用
    public bool ValidateAndConsume(string? captchaId, string? code)
    {
        if (string.IsNullOrWhiteSpace(captchaId) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var key = BuildKey(captchaId);
        string? expected;

        // 读取与删除放在同一把锁内，两个并发请求只有一个能取得验证码
        lock (_consumeLock)
        {
            if (!_cache.TryGetValue(key, out expected) || string.IsNullOrEmpty(expected))
            {
                return false;
            }

            // 无论校验成功与否都删除，避免重复尝试同一验证码
            _cache.Remove(key);
        }

        return HashHelper.FixedTimeEquals(expected, code.Trim().ToUpperInvariant());
    }

    // 组装缓存键，验证码按会话随机标识隔离
    private static string BuildKey(string captchaId) => $"captcha:{captchaId}";

    // 生成带干扰线与随机旋转的 SVG 验证码图片
    private static string BuildSvgDataUrl(string code)
    {
        // 生成指定上限内的随机整数
        static int NextUpTo(int maxExclusive) => RandomNumberGenerator.GetInt32(maxExclusive);

        // 生成指定区间内的随机整数
        static int NextInRange(int minInclusive, int maxExclusive) => RandomNumberGenerator.GetInt32(minInclusive, maxExclusive);

        var builder = new StringBuilder(2048);
        builder.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"40\" viewBox=\"0 0 120 40\">");
        builder.Append("<rect width=\"120\" height=\"40\" fill=\"#f2f6fa\"/>");

        // 干扰线
        for (var index = 0; index < 5; index++)
        {
            builder.Append($"<line x1=\"{NextUpTo(120)}\" y1=\"{NextUpTo(40)}\" x2=\"{NextUpTo(120)}\" y2=\"{NextUpTo(40)}\" stroke=\"#{NextInRange(0x99, 0xCC):x2}{NextInRange(0x99, 0xCC):x2}{NextInRange(0x99, 0xCC):x2}\" stroke-width=\"1\"/>");
        }

        // 字符逐个旋转并着色
        for (var index = 0; index < code.Length; index++)
        {
            var x = 12 + index * 26;
            var y = 27 + NextInRange(-3, 4);
            var angle = NextInRange(-18, 19);
            var color = $"#{NextInRange(0x22, 0x77):x2}{NextInRange(0x22, 0x77):x2}{NextInRange(0x88, 0xCC):x2}";
            builder.Append($"<text x=\"{x}\" y=\"{y}\" font-size=\"26\" font-family=\"Arial,Helvetica,sans-serif\" font-weight=\"bold\" fill=\"{color}\" transform=\"rotate({angle} {x} {y})\">{code[index]}</text>");
        }

        builder.Append("</svg>");

        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(builder.ToString()));
        return $"data:image/svg+xml;base64,{base64}";
    }
}

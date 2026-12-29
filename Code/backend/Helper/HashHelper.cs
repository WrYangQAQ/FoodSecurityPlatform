using System.Security.Cryptography;
using System.Text;

namespace FSSystem.Helper;

// 哈希与随机数工具，统一全系统的摘要输出格式
public static class HashHelper
{
    // 计算字符串的 SHA-256 摘要，输出小写十六进制
    public static string Sha256Hex(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexStringLower(bytes);
    }

    // 计算字节数组的 SHA-256 摘要，用于文件内容校验
    public static string Sha256Hex(byte[] data)
    {
        return Convert.ToHexStringLower(SHA256.HashData(data));
    }

    // 计算文件流的 SHA-256 摘要，读取完成后把流位置复位
    public static async Task<string> Sha256HexAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        var originPosition = stream.CanSeek ? stream.Position : 0;
        if (stream.CanSeek)
        {
            stream.Position = 0;
        }

        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        if (stream.CanSeek)
        {
            stream.Position = originPosition;
        }

        return Convert.ToHexStringLower(hash);
    }

    // 生成指定长度的密码学随机字节并做 Base64Url 编码，用于刷新令牌
    public static string CreateRandomToken(int byteLength = 64)
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(byteLength));
    }

    // 生成小写十六进制随机串，用于溯源码、存证编号等业务标识
    public static string CreateRandomHex(int byteLength)
    {
        return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(byteLength));
    }

    // 把字节数组编码为 URL 安全的 Base64 字符串
    public static string Base64UrlEncode(byte[] data)
    {
        return Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    // 以固定时间方式比较两个字符串，避免通过响应耗时推断验证码或令牌
    public static bool FixedTimeEquals(string? left, string? right)
    {
        if (left is null || right is null)
        {
            return false;
        }

        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }
}

namespace FSSystem.Helper;

// 脱敏工具：日志、审计与公开查询结果中的敏感信息都要经过这里处理
public static class MaskHelper
{
    // 姓名脱敏，保留首字其余用星号替代
    public static string? Name(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var text = value.Trim();
        return text.Length <= 1 ? "*" : text[..1] + new string('*', Math.Min(text.Length - 1, 3));
    }

    // 安全截取摘要用于展示，原文过短或为空时不会越界
    public static string? ShortHash(string? hash, int maxLength)
    {
        if (string.IsNullOrEmpty(hash) || maxLength <= 0)
        {
            return hash;
        }

        return hash.Length <= maxLength ? hash : hash[..maxLength];
    }

    // 手机号脱敏，保留前三位与后四位
    public static string? Phone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var text = value.Trim();
        return text.Length < 7 ? "***" : text[..3] + new string('*', text.Length - 7) + text[^4..];
    }

    // 溯源码脱敏，保留前两位与后两位，避免查询记录泄露完整码
    public static string? Code(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var text = value.Trim();
        return text.Length <= 4 ? "****" : text[..2] + new string('*', Math.Min(text.Length - 4, 4)) + text[^2..];
    }

    // 证件与执照编号脱敏，保留前两位与后两位
    public static string? License(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var text = value.Trim();
        return text.Length <= 4 ? "****" : text[..2] + new string('*', text.Length - 4) + text[^2..];
    }

    // 通用文本脱敏，超长时截断，防止审计详情被写入大量原文
    public static string? Text(string? value, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        var text = value.Trim();
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }
}

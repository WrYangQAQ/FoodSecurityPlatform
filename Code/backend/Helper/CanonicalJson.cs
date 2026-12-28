using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace FSSystem.Helper;

// 快照规范化器：按版本 1 规则把业务数据转换成可稳定复算摘要的紧凑 JSON
public static class CanonicalJson
{
    // 规范化规则版本号，规则调整时必须升版本并保留旧版本实现
    public const int Version = 1;

    // 统一的字符串转义器，保证写入与校验使用同一种转义结果
    private static readonly JavaScriptEncoder Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;

    // 把快照字典序列化为属性名序数升序、null 不省略的紧凑 JSON
    public static string Serialize(IReadOnlyDictionary<string, object?> payload)
    {
        var builder = new StringBuilder(512);
        WriteObject(builder, payload);
        return builder.ToString();
    }

    // 递归规范化外部传入的 JSON 文本，供业务 JSON 字段参与快照摘要
    public static string Normalize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return "null";
        }

        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        var builder = new StringBuilder(json.Length + 16);
        WriteElement(builder, document.RootElement);
        return builder.ToString();
    }

    // 按属性名序数升序写出对象，保证同样内容永远得到同一段字符串
    private static void WriteObject(StringBuilder builder, IReadOnlyDictionary<string, object?> payload)
    {
        builder.Append('{');
        var isFirst = true;
        foreach (var pair in payload.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            if (!isFirst)
            {
                builder.Append(',');
            }

            isFirst = false;
            WriteString(builder, pair.Key);
            builder.Append(':');
            WriteValue(builder, pair.Value);
        }

        builder.Append('}');
    }

    // 按值类型选择固定的序列化形式，时间、日期与金额使用约定格式
    private static void WriteValue(StringBuilder builder, object? value)
    {
        switch (value)
        {
            case null:
                builder.Append("null");
                return;
            case string text:
                WriteString(builder, text);
                return;
            case bool flag:
                builder.Append(flag ? "true" : "false");
                return;
            case DateTime dateTime:
                // 数据库 datetime2 读出时没有时区标记，按系统约定视为 UTC，避免按服务器本地时区换算
                var utcValue = dateTime.Kind switch
                {
                    DateTimeKind.Utc => dateTime,
                    DateTimeKind.Local => dateTime.ToUniversalTime(),
                    _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc),
                };
                WriteString(builder, utcValue.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture));
                return;
            case DateTimeOffset dateTimeOffset:
                WriteString(builder, dateTimeOffset.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture));
                return;
            case DateOnly date:
                WriteString(builder, date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                return;
            case decimal number:
                WriteString(builder, number.ToString("F2", CultureInfo.InvariantCulture));
                return;
            case double doubleNumber:
                WriteString(builder, doubleNumber.ToString("R", CultureInfo.InvariantCulture));
                return;
            case float floatNumber:
                WriteString(builder, floatNumber.ToString("R", CultureInfo.InvariantCulture));
                return;
            case byte or sbyte or short or ushort or int or uint or long or ulong:
                builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                return;
            case System.Enum enumValue:
                builder.Append(Convert.ToInt64(enumValue, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                return;
            case JsonElement element:
                WriteElement(builder, element);
                return;
            case IReadOnlyDictionary<string, object?> dictionary:
                WriteObject(builder, dictionary);
                return;
            case IDictionary<string, object?> mutableDictionary:
                WriteObject(builder, new Dictionary<string, object?>(mutableDictionary, StringComparer.Ordinal));
                return;
            case IEnumerable<object?> items:
                builder.Append('[');
                var isFirst = true;
                foreach (var item in items)
                {
                    if (!isFirst)
                    {
                        builder.Append(',');
                    }

                    isFirst = false;
                    WriteValue(builder, item);
                }

                builder.Append(']');
                return;
            default:
                WriteString(builder, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                return;
        }
    }

    // 规范化 JSON 文档节点，对象属性同样按序数升序输出
    private static void WriteElement(StringBuilder builder, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                builder.Append('{');
                var isFirst = true;
                foreach (var property in element.EnumerateObject().OrderBy(item => item.Name, StringComparer.Ordinal))
                {
                    if (!isFirst)
                    {
                        builder.Append(',');
                    }

                    isFirst = false;
                    WriteString(builder, property.Name);
                    builder.Append(':');
                    WriteElement(builder, property.Value);
                }

                builder.Append('}');
                return;
            case JsonValueKind.Array:
                builder.Append('[');
                var firstItem = true;
                foreach (var item in element.EnumerateArray())
                {
                    if (!firstItem)
                    {
                        builder.Append(',');
                    }

                    firstItem = false;
                    WriteElement(builder, item);
                }

                builder.Append(']');
                return;
            case JsonValueKind.String:
                WriteString(builder, element.GetString() ?? string.Empty);
                return;
            case JsonValueKind.Number:
                builder.Append(element.GetRawText());
                return;
            case JsonValueKind.True:
                builder.Append("true");
                return;
            case JsonValueKind.False:
                builder.Append("false");
                return;
            default:
                builder.Append("null");
                return;
        }
    }

    // 写出带引号并统一转义的 JSON 字符串
    private static void WriteString(StringBuilder builder, string value)
    {
        builder.Append('"');
        builder.Append(JsonEncodedText.Encode(value, Encoder).ToString());
        builder.Append('"');
    }
}

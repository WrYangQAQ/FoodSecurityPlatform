using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FSSystem.Helper;

// 统一把接口中的 DateTime 输出为带 Z 的 UTC，避免前端把无时区字符串当本地时间
public class UtcDateTimeConverter : JsonConverter<DateTime>
{
    // 读取时保留输入中的时区信息，后续业务统一转 UTC
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString();
            if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed))
            {
                return parsed;
            }
        }

        return reader.GetDateTime();
    }

    // 写入时把 Unspecified 视为数据库中的 UTC，并显式追加 Z
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        var utc = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        };

        writer.WriteStringValue(utc.ToString("O", CultureInfo.InvariantCulture));
    }
}

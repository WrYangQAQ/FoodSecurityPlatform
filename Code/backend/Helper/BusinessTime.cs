namespace FSSystem.Helper;

// 业务时间工具：按配置时区计算自然日边界，避免统计按 UTC 切分
public static class BusinessTime
{
    // 解析配置的时区，无效或未配置时回退到 UTC
    public static TimeZoneInfo Resolve(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            // Windows 只认注册表时区名，把 IANA 名称转换为 Windows 名称后重试
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId))
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                }
                catch (TimeZoneNotFoundException)
                {
                    return TimeZoneInfo.Utc;
                }
                catch (InvalidTimeZoneException)
                {
                    return TimeZoneInfo.Utc;
                }
            }

            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    // 转换为 SQL Server AT TIME ZONE 使用的 Windows 时区名，无效配置统一回退 UTC
    public static string ToSqlTimeZoneId(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return "UTC";
        }

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId))
        {
            try
            {
                _ = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                return windowsId;
            }
            catch (TimeZoneNotFoundException)
            {
                return "UTC";
            }
            catch (InvalidTimeZoneException)
            {
                return "UTC";
            }
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return timeZoneId;
        }
        catch (TimeZoneNotFoundException)
        {
            return "UTC";
        }
        catch (InvalidTimeZoneException)
        {
            return "UTC";
        }
    }

    // 获取业务时区中指定偏移天数那一天的 UTC 起点
    public static DateTime DayStartUtc(TimeZoneInfo timeZone, int daysBack = 0)
    {
        var nowLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
        var localDate = nowLocal.Date.AddDays(-daysBack);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified), timeZone);
    }

    // 把数据库中的 UTC 时间转换为业务时区时间
    public static DateTime ToLocal(TimeZoneInfo timeZone, DateTime utc)
    {
        var value = utc.Kind == DateTimeKind.Utc ? utc : DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(value, timeZone);
    }
}

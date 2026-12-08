namespace Focal.Web.Services;

public interface IUserTimeZoneService
{
    TimeZoneInfo ResolveTimeZone(string? timeZoneId);
    DateTime ConvertFromUtc(DateTime utcDateTime, string? timeZoneId);
    DateTime GetLocalDateStartUtc(DateTime utcNow, string? timeZoneId);
    DateOnly GetLocalDate(DateTime utcNow, string? timeZoneId);
}

public sealed class UserTimeZoneService : IUserTimeZoneService
{
    public TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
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

    public DateTime ConvertFromUtc(DateTime utcDateTime, string? timeZoneId)
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        var tz = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
    }

    public DateTime GetLocalDateStartUtc(DateTime utcNow, string? timeZoneId)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var utc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        var localMidnight = DateTime.SpecifyKind(localNow.Date, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localMidnight, tz);
    }

    public DateOnly GetLocalDate(DateTime utcNow, string? timeZoneId)
    {
        var local = ConvertFromUtc(utcNow, timeZoneId);
        return DateOnly.FromDateTime(local);
    }
}

namespace ClinicaDental.Models;

public static class ClinicTime
{
    private static readonly TimeZoneInfo Zone = FindZone();

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Zone);

    public static DateTime ToUtc(DateTime value)
    {
        if (value.Kind == DateTimeKind.Utc) return value;
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(value, DateTimeKind.Unspecified), Zone);
    }

    public static DateTime FromUtc(DateTime value)
    {
        if (value.Kind == DateTimeKind.Unspecified) return value;
        if (value.Kind == DateTimeKind.Local) return TimeZoneInfo.ConvertTime(value, Zone);
        var utc = value;
        return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone);
    }

    private static TimeZoneInfo FindZone()
    {
        foreach (var id in new[] { "America/Caracas", "Venezuela Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Local;
    }
}

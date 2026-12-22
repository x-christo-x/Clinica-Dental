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
        // Supabase `timestamp with time zone` values are UTC. Depending on the
        // Npgsql mapping and the existing column definition, they can arrive as
        // Utc or Unspecified. Treating Unspecified as local time was displaying
        // the raw database value and shifted appointment labels incorrectly.
        if (value.Kind == DateTimeKind.Unspecified)
            value = DateTime.SpecifyKind(value, DateTimeKind.Utc);
        if (value.Kind == DateTimeKind.Local)
            return TimeZoneInfo.ConvertTime(value, Zone);
        return TimeZoneInfo.ConvertTimeFromUtc(value, Zone);
    }

    private static TimeZoneInfo FindZone()
    {
        foreach (var id in new[] { "America/La_Paz", "SA Western Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Local;
    }
}

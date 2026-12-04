namespace Car.Application.Reminders;

public static class PlantTimeZone
{
    public static TimeZoneInfo Resolve(string configuredTimeZone)
    {
        if (string.IsNullOrWhiteSpace(configuredTimeZone))
            throw new InvalidOperationException("Reminders:PlantTimeZone is required.");

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(configuredTimeZone);
        }
        catch (TimeZoneNotFoundException)
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(configuredTimeZone, out var windowsId))
                return TimeZoneInfo.FindSystemTimeZoneById(windowsId);

            if (TimeZoneInfo.TryConvertWindowsIdToIanaId(configuredTimeZone, out var ianaId))
                return TimeZoneInfo.FindSystemTimeZoneById(ianaId);
            throw;
        }
    }
}

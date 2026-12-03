namespace Ordella_deliverable2.Services;

/// <summary>
/// All timestamps are stored in UTC. The business time zone (config "Ordella:TimeZone",
/// IANA or Windows id) is used for display and for grouping orders into calendar days, so the
/// result is identical on a developer PC and on Azure App Service (whose server clock is UTC).
/// </summary>
public interface IStoreClock
{
    TimeZoneInfo Zone { get; }
    DateTime UtcNow { get; }
    DateTime LocalNow { get; }
    DateTime ToLocal(DateTime utc);
    DateTime ToUtc(DateTime local);
}

public sealed class StoreClock : IStoreClock
{
    public StoreClock(IConfiguration config, ILogger<StoreClock> logger)
    {
        var id = config["Ordella:TimeZone"];
        Zone = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(id))
        {
            try { Zone = TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
            {
                logger.LogWarning("Time zone {Zone} not found; using UTC.", id);
            }
        }
    }

    public TimeZoneInfo Zone { get; }
    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime LocalNow => ToLocal(DateTime.UtcNow);
    public DateTime ToLocal(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
    public DateTime ToUtc(DateTime local) => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);
}

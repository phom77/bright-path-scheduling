using System.Globalization;

namespace BrightPath.Api.Clock;

/// <summary>A clock fixed at the configured instant (<c>Clock:Now</c>); never reads the real time.</summary>
public class PinnedTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <summary>Local time is a fixed +07:00 (Vietnam has no DST).</summary>
    public static readonly TimeSpan LocalOffset = TimeSpan.FromHours(7);

    public static PinnedTimeProvider FromConfiguration(IConfiguration config)
    {
        var raw = config["Clock:Now"];
        if (string.IsNullOrWhiteSpace(raw))
            throw new InvalidOperationException("Clock:Now is not set (e.g. 2026-03-05T17:00:00+07:00).");
        if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new InvalidOperationException($"Clock:Now is not a valid ISO timestamp with offset: '{raw}'.");
        return new PinnedTimeProvider(parsed);
    }

    public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
}

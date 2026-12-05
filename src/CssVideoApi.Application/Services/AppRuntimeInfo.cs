using CssVideoApi.Application.Abstractions;

namespace CssVideoApi.Application.Services;

/// <summary>Момент запуска приложения — для uptime в /api/stats и /api/health.</summary>
public sealed class AppRuntimeInfo
{
    public AppRuntimeInfo(IClock clock)
    {
        StartedAtUtc = clock.UtcNow;
    }

    public DateTimeOffset StartedAtUtc { get; }

    public double UptimeSeconds(IClock clock) => (clock.UtcNow - StartedAtUtc).TotalSeconds;
}

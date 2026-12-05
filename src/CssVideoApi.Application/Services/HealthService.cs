using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Проверка здоровья: /api/health — рендерер (Chromium), кодировщик (ffmpeg), хранилище.
/// </summary>
public sealed class HealthService(
    IFrameRenderer renderer,
    IVideoEncoder encoder,
    IVideoStorage storage,
    AppRuntimeInfo runtime,
    IClock clock)
{
    public async Task<HealthReportDto> GetReportAsync(CancellationToken cancellationToken = default)
    {
        var frameHealth = await renderer.CheckHealthAsync(cancellationToken);
        var encoderHealth = await encoder.CheckHealthAsync(cancellationToken);
        var storageOk = await storage.IsWritableAsync(cancellationToken);

        var checks = new List<HealthComponentDto>
        {
            new() { Name = "renderer", Ok = frameHealth.Ok, Detail = frameHealth.Detail },
            new() { Name = "encoder", Ok = encoderHealth.Ok, Detail = encoderHealth.Detail },
            new() { Name = "storage", Ok = storageOk, Detail = storageOk ? "Хранилище доступно на запись" : "Хранилище недоступно на запись" },
        };

        var status = checks.All(c => c.Ok) ? "ok" : "degraded";

        return new HealthReportDto
        {
            Status = status,
            UptimeSeconds = Math.Round(runtime.UptimeSeconds(clock), 1),
            Checks = checks,
        };
    }
}

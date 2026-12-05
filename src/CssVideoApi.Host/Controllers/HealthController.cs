using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Проверка здоровья: renderer (Chromium), encoder (ffmpeg), storage.
/// 200 — сервис работает; 503 — хранилище недоступно (рендер невозможен).
/// </summary>
[ApiController]
[Route("api/health")]
public sealed class HealthController(HealthService health) : ControllerBase
{
    /// <summary>Живость и состояние компонентов.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(HealthReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthReportDto), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default)
    {
        var report = await health.GetReportAsync(cancellationToken);

        var storageOk = report.Checks.FirstOrDefault(c => c.Name == "storage")?.Ok ?? false;
        return storageOk ? Ok(report) : StatusCode(StatusCodes.Status503ServiceUnavailable, report);
    }
}

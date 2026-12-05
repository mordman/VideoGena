using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Статистика сервиса.
/// </summary>
[ApiController]
[Route("api/stats")]
[Produces("application/json")]
public sealed class StatsController(StatsService stats) : ControllerBase
{
    /// <summary>Счётчики задач, кадров, байтов; глубина очереди; uptime.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(StatsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default) =>
        Ok(await stats.GetAsync(cancellationToken));
}

using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Библиотека сохранённых сценариев (шаблонов видео).
/// </summary>
[ApiController]
[Route("api/scenarios")]
[Produces("application/json")]
public sealed class ScenariosController(ScenarioService scenarios, RenderService renderService) : ControllerBase
{
    /// <summary>Список сценариев.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ScenarioDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken = default) =>
        Ok(await scenarios.ListAsync(cancellationToken));

    /// <summary>Получить сценарий по id.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ScenarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default) =>
        Ok(await scenarios.GetAsync(id, cancellationToken));

    /// <summary>Создать сценарий. Имя уникально (409 при дубликате).</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ScenarioDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateScenarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var created = await scenarios.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Обновить сценарий.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(ScenarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] UpdateScenarioRequest request,
        CancellationToken cancellationToken = default) =>
        Ok(await scenarios.UpdateAsync(id, request, cancellationToken));

    /// <summary>Удалить сценарий.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        await scenarios.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Запустить рендер сохранённого сценария.
    /// Тело опционально: { "name": "...", "format": "mp4" }.
    /// </summary>
    [HttpPost("{id:guid}/render")]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Render(
        Guid id,
        [FromBody] ScenarioRenderRequest? request,
        [FromQuery] bool wait = false,
        CancellationToken cancellationToken = default)
    {
        var job = await renderService.RenderAsync(
            new RenderRequest
            {
                Name = request?.Name,
                Format = request?.Format,
                ScenarioId = id,
            },
            wait,
            cancellationToken);

        if (wait && job.Status is nameof(RenderStatus.Succeeded) or nameof(RenderStatus.Failed))
        {
            return Ok(job);
        }

        Response.Headers.RetryAfter = "2";
        return AcceptedAtAction("GetById", "Videos", new { id = job.Id }, job);
    }
}

/// <summary>Опции рендера сохранённого сценария.</summary>
public sealed class ScenarioRenderRequest
{
    /// <summary>Имя задачи (по умолчанию — имя видео).</summary>
    public string? Name { get; set; }

    /// <summary>Формат: mp4 (по умолчанию), webm, gif.</summary>
    public string? Format { get; set; }
}

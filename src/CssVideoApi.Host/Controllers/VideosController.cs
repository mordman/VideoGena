using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Задачи рендеринга видео. Гибридная модель:
/// POST без параметров → задача в очереди, ответ 202 + опрос статуса;
/// POST ?wait=true → сервер ждёт готовности до Render:SyncWaitTimeoutSeconds.
/// </summary>
[ApiController]
[Route("api/videos")]
[Produces("application/json")]
public sealed class VideosController(RenderService renderService) : ControllerBase
{
    /// <summary>Запустить рендер видео (inline-сценарий или по scenarioId).</summary>
    /// <param name="wait">true — ждать готовности (до таймаута), иначе вернуть 202 сразу.</param>
    [HttpPost]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Render(
        [FromBody] RenderRequest request,
        [FromQuery] bool wait = false,
        CancellationToken cancellationToken = default)
    {
        var job = await renderService.RenderAsync(request, wait, cancellationToken);

        // wait=true: 200 — задача завершилась (успех или провал, статус в теле);
        // 202 — таймаут ожидания, задача ещё в работе (Retry-After подсказывает паузу опроса).
        if (wait && job.Status is nameof(RenderStatus.Succeeded) or nameof(RenderStatus.Failed))
        {
            return Ok(job);
        }

        Response.Headers.RetryAfter = "2";
        return AcceptedAtAction(nameof(GetById), new { id = job.Id }, job);
    }

    /// <summary>Список задач, свежие первыми. Фильтр по ?status=queued|rendering|encoding|succeeded|failed.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<RenderJobDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        RenderStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<RenderStatus>(status, ignoreCase: true, out var value))
            {
                throw new ValidationException(
                    [$"status '{status}' неизвестен; доступные: {string.Join(", ", Enum.GetNames<RenderStatus>()).ToLowerInvariant()}."]);
            }

            parsed = value;
        }

        return Ok(await renderService.ListAsync(parsed, cancellationToken));
    }

    /// <summary>Статус задачи рендеринга.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken = default) =>
        Ok(await renderService.GetAsync(id, cancellationToken));

    /// <summary>Скачать готовое видео (mp4/webm/gif). 409 — если ещё рендерится.</summary>
    [HttpGet("{id:guid}/content")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK, "video/mp4", "video/webm", "image/gif")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DownloadContent(Guid id, CancellationToken cancellationToken = default)
    {
        var (content, fileName, contentType) = await renderService.OpenContentAsync(id, cancellationToken);
        return File(content, contentType, fileName);
    }

    /// <summary>Удалить задачу и её файл.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        await renderService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

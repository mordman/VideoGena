using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Превью-кадр видео в момент времени t — без рендера всего ролика.
/// </summary>
[ApiController]
[Route("api/preview")]
public sealed class PreviewController(PreviewService preview) : ControllerBase
{
    /// <summary>
    /// PNG-кадр по сценарию. Тело: { "scenarioId": "..." , "t": 1.5 } или
    /// { "script": { ...data.json... }, "t": 1.5 }. По умолчанию t = 0.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "image/png")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Frame(
        [FromBody] PreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        var png = await preview.RenderPreviewAsync(request, cancellationToken);
        return File(png, "image/png");
    }
}

using System.Text.Json;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Рендер видео из HTML+CSS+JS-шаблона: multipart/form-data с частями
/// template (HTML), data (JSON подстановки), settings (JSON настройки),
/// audio (wav/mp3, опционально) и name.
/// </summary>
[ApiController]
[Route("api/template-videos")]
[Produces("application/json")]
public sealed class TemplateVideosController(
    TemplateRenderService renders,
    TemplatePreviewService preview) : ControllerBase
{
    /// <summary>
    /// Запустить рендер из шаблона. Звук mux'ится в видео и по длине совпадает с ним:
    /// без явной duration видео берёт длительность звука; при явной duration
    /// звук подрезается/дополняется тишиной. GIF звук не поддерживает.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(RenderJobDto), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Render(
        [FromForm] TemplateRenderForm form,
        [FromQuery] bool wait = false,
        CancellationToken cancellationToken = default)
    {
        var input = await ToInputAsync(form, cancellationToken);
        var job = await renders.RenderAsync(input, wait, cancellationToken);

        if (wait && job.Status is nameof(RenderStatus.Succeeded) or nameof(RenderStatus.Failed))
        {
            return Ok(job);
        }

        Response.Headers.RetryAfter = "2";
        return AcceptedAtAction("GetById", "Videos", new { id = job.Id }, job);
    }

    /// <summary>
    /// Превью-кадр шаблона без рендера ролика: те же части + поле t (секунды).
    /// Ответ — PNG. Если приложен звук, длительность (и window.__duration)
    /// вычисляется по тем же правилам, что и при рендере, — кадр совпадает с видео.
    /// </summary>
    [HttpPost("preview")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "image/png")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Preview(
        [FromForm] TemplatePreviewForm form,
        CancellationToken cancellationToken = default)
    {
        var input = await ToInputAsync(form, cancellationToken);
        var png = await preview.RenderPreviewAsync(input, form.T ?? 0, cancellationToken);
        return File(png, "image/png");
    }

    private static async Task<TemplateRenderInput> ToInputAsync(ITemplateForm form, CancellationToken cancellationToken)
    {
        if (form.Template is null || form.Template.Length == 0)
        {
            throw new ValidationException(["template обязателен: файл HTML/CSS/JS-шаблона."]);
        }

        using var templateReader = form.Template.OpenReadStream();
        using var templateMemory = new MemoryStream();
        await templateReader.CopyToAsync(templateMemory, cancellationToken);
        var templateHtml = System.Text.Encoding.UTF8.GetString(templateMemory.ToArray());

        (byte[] Content, string FileName)? audio = null;
        if (form.Audio is { Length: > 0 })
        {
            using var audioReader = form.Audio.OpenReadStream();
            using var audioMemory = new MemoryStream();
            await audioReader.CopyToAsync(audioMemory, 32 * 1024 * 1024, cancellationToken);
            audio = (audioMemory.ToArray(), form.Audio.FileName);
        }

        return new TemplateRenderInput
        {
            TemplateHtml = templateHtml,
            DataJson = string.IsNullOrWhiteSpace(form.Data) ? null : form.Data,
            Settings = ParseSettings(form.Settings),
            Name = form.Name,
            Audio = audio,
        };
    }

    private static TemplateSettingsDto ParseSettings(string? settingsJson)
    {
        if (string.IsNullOrWhiteSpace(settingsJson))
        {
            return new TemplateSettingsDto();
        }

        try
        {
            return JsonSerializer.Deserialize<TemplateSettingsDto>(
                       settingsJson,
                       new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true })
                   ?? new TemplateSettingsDto();
        }
        catch (JsonException ex)
        {
            throw new ValidationException([$"settings не является корректным JSON: {ex.Message}"]);
        }
    }
}

/// <summary>Общая часть multipart-форм шаблонов.</summary>
public interface ITemplateForm
{
    /// <summary>HTML+CSS+JS-файл шаблона (обязательно). Плейсхолдеры {{ключ.путь}}.</summary>
    IFormFile? Template { get; }

    /// <summary>JSON-объект с данными подстановки.</summary>
    string? Data { get; }

    /// <summary>Настройки: { width, height, fps, duration, format }.</summary>
    string? Settings { get; }

    /// <summary>Имя задачи (опционально).</summary>
    string? Name { get; }

    /// <summary>Звук: .wav или .mp3 (опционально).</summary>
    IFormFile? Audio { get; }
}

/// <summary>Multipart-форма рендера шаблона.</summary>
public sealed class TemplateRenderForm : ITemplateForm
{
    public IFormFile? Template { get; set; }

    public string? Data { get; set; }

    public string? Settings { get; set; }

    public string? Name { get; set; }

    public IFormFile? Audio { get; set; }
}

/// <summary>Multipart-форма превью шаблона.</summary>
public sealed class TemplatePreviewForm : ITemplateForm
{
    public IFormFile? Template { get; set; }

    public string? Data { get; set; }

    public string? Settings { get; set; }

    public string? Name { get; set; }

    public IFormFile? Audio { get; set; }

    /// <summary>Момент времени кадра, секунды. По умолчанию 0.</summary>
    public double? T { get; set; }
}

namespace CssVideoApi.Application.Dtos;

/// <summary>
/// Запрос на рендер видео: либо inline-сценарий (script),
/// либо ссылка на сохранённый (scenarioId).
/// </summary>
public sealed class RenderRequest
{
    public string? Name { get; set; }

    /// <summary>Формат: mp4 (по умолчанию), webm или gif.</summary>
    public string? Format { get; set; }

    public Guid? ScenarioId { get; set; }

    public VideoScriptDto? Script { get; set; }
}

/// <summary>Запрос превью-кадра: script или scenarioId + момент времени.</summary>
public sealed class PreviewRequest
{
    public Guid? ScenarioId { get; set; }

    public VideoScriptDto? Script { get; set; }

    /// <summary>Момент времени, секунды от начала видео. По умолчанию 0.</summary>
    public double? T { get; set; }
}

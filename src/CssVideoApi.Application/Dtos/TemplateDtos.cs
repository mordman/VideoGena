using System.Text.Json.Serialization;

namespace CssVideoApi.Application.Dtos;

/// <summary>
/// Настройки генерации видео из шаблона (multipart-поле "settings").
/// </summary>
public sealed class TemplateSettingsDto
{
    /// <summary>Ширина, px (64–3840, чётное). По умолчанию 1280.</summary>
    public int? Width { get; set; }

    /// <summary>Высота, px (64–2160, чётное). По умолчанию 720.</summary>
    public int? Height { get; set; }

    /// <summary>Частота кадров, 1–60. По умолчанию 30.</summary>
    public int? Fps { get; set; }

    /// <summary>
    /// Длительность, с (0.5–60). Если задан звук и duration не указана —
    /// длительность берётся из звука (с округлением вверх до целого кадра).
    /// </summary>
    public double? Duration { get; set; }

    /// <summary>Формат: mp4 (по умолчанию), webm или gif. GIF не поддерживает звук.</summary>
    public string? Format { get; set; }
}

/// <summary>Разобранный multipart-запрос рендера шаблона (сервисный уровень).</summary>
public sealed class TemplateRenderInput
{
    public required string TemplateHtml { get; init; }

    /// <summary>JSON-объект с данными подстановки или null.</summary>
    public string? DataJson { get; init; }

    public required TemplateSettingsDto Settings { get; init; }

    /// <summary>Имя задачи (опционально).</summary>
    public string? Name { get; init; }

    /// <summary>Звук: содержимое + имя файла (.wav/.mp3), или null.</summary>
    public (byte[] Content, string FileName)? Audio { get; init; }
}

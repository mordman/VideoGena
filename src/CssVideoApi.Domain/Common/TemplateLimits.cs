namespace CssVideoApi.Domain.Common;

/// <summary>
/// Ограничения для рендера по HTML-шаблону (POST /api/template-videos).
/// </summary>
public static class TemplateLimits
{
    public const int MaxTemplateBytes = 512 * 1024;
    public const int MaxDataBytes = 256 * 1024;
    public const int MaxAudioBytes = 25 * 1024 * 1024;

    /// <summary>Разрешённые расширения аудио (остальные → 400).</summary>
    public static readonly IReadOnlyList<string> AllowedAudioExtensions = [".wav", ".mp3"];

    /// <summary>
    /// Если звук передан, а duration не задан, видео берёт длительность звука
    /// (округление вверх до целого кадра). Заданная duration приоритетнее:
    /// звук подрежется или дополнится тишиной до точной длины видео.
    /// </summary>
    public const bool AudioDurationFillsVideo = true;
}

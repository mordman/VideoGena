namespace CssVideoApi.Domain.Common;

/// <summary>
/// Границы видео-спецификации. Значения защитят память сервера
/// (кадры рендерятся в RAM до передачи в ffmpeg) и совместимость с кодеками.
/// </summary>
public static class VideoLimits
{
    public const int MinWidth = 64;
    public const int MaxWidth = 3840;
    public const int MinHeight = 64;
    public const int MaxHeight = 2160;
    public const int MinFps = 1;
    public const int MaxFps = 60;
    public const double MinDurationSeconds = 0.5;
    public const double MaxDurationSeconds = 60;

    /// <summary>Верхний предел количества кадров (60 c × 30 fps).</summary>
    public const int MaxFrames = 1800;

    public const int MaxScenes = 50;
    public const int MaxTextLength = 200;
    public const int MinFontSize = 8;
    public const int MaxFontSize = 512;

    /// <summary>Минимальная длительность одной сцены, секунды.</summary>
    public const double MinSceneSeconds = 0.05;

    public const string DefaultBackground = "#111111";

    public const int ScenarioNameMaxLength = 100;
    public const int ScenarioDescriptionMaxLength = 500;
}

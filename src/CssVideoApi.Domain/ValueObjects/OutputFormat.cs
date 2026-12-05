namespace CssVideoApi.Domain.ValueObjects;

/// <summary>
/// Выходной формат видео.
/// </summary>
public enum OutputFormat
{
    Mp4,
    Webm,
    Gif,
}

public static class OutputFormatExtensions
{
    /// <summary>Расширение файла без точки.</summary>
    public static string Extension(this OutputFormat format) => format switch
    {
        OutputFormat.Mp4 => "mp4",
        OutputFormat.Webm => "webm",
        OutputFormat.Gif => "gif",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };

    /// <summary>MIME-тип для HTTP-ответа.</summary>
    public static string ContentType(this OutputFormat format) => format switch
    {
        OutputFormat.Mp4 => "video/mp4",
        OutputFormat.Webm => "video/webm",
        OutputFormat.Gif => "image/gif",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };

    /// <summary>Человекочитаемое имя контейнера ffmpeg.</summary>
    public static string Container(this OutputFormat format) => format switch
    {
        OutputFormat.Mp4 => "mp4",
        OutputFormat.Webm => "webm",
        OutputFormat.Gif => "gif",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
    };

    public static bool TryParse(string? value, out OutputFormat format)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case null:
            case "":
            case "mp4":
                format = OutputFormat.Mp4;
                return true;
            case "webm":
                format = OutputFormat.Webm;
                return true;
            case "gif":
                format = OutputFormat.Gif;
                return true;
            default:
                format = default;
                return false;
        }
    }
}

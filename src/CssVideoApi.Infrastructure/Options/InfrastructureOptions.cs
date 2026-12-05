namespace CssVideoApi.Infrastructure.Options;

/// <summary>Секция "Rendering": движок рендера кадров.</summary>
public sealed class RenderingOptions
{
    /// <summary>
    /// Путь к Chromium/Chrome. Пусто — использовать браузеры Playwright
    /// (PLAYWRIGHT_BROWSERS_PATH). В Docker: /usr/bin/chromium.
    /// </summary>
    public string? ChromiumExecutablePath { get; set; }

    /// <summary>Дополнительные флаги запуска браузера.</summary>
    public List<string> LaunchArgs { get; set; } = [];

    /// <summary>Таймаут навигации страницы, мс.</summary>
    public int NavigationTimeoutMs { get; set; } = 15_000;

    /// <summary>Таймаут одного скриншота, мс.</summary>
    public int ScreenshotTimeoutMs { get; set; } = 15_000;
}

/// <summary>Секция "Encoding": ffmpeg.</summary>
public sealed class EncodingOptions
{
    /// <summary>Путь к ffmpeg (по умолчанию — из PATH).</summary>
    public string FfmpegPath { get; set; } = "ffmpeg";

    /// <summary>Путь к ffprobe — измерение длительности звука шаблона.</summary>
    public string FfprobePath { get; set; } = "ffprobe";
}

/// <summary>Секция "Storage": файловое хранилище видео.</summary>
public sealed class StorageOptions
{
    /// <summary>Каталог файлов относительно рабочей директории. Поддерживает абсолютные пути.</summary>
    public string Root { get; set; } = "data/videos";
}

using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Infrastructure.Encoding;

/// <summary>
/// Аргументы командной строки ffmpeg. Вынесены в чистые функции для unit-тестов.
/// Кадры идут в stdin по конвейеру PNG-потоком (image2pipe),
/// результат пишется во временный файл <paramref name="outputPath"/>,
/// откуда копируется в целевой поток (mp4 с +faststart требует seekable-вывод).
/// Звук (если есть) подключается вторым входом и приводится к точной длине видео:
/// apad досыпает тишину, -t {длительность видео} срезает лишнее — дорожки совпадают.
/// </summary>
public static class FfmpegArgumentBuilder
{
    public static IReadOnlyList<string> Build(RenderSpec spec, OutputFormat format, string outputPath) =>
        Build(spec, format, outputPath, audioPath: null);

    public static IReadOnlyList<string> Build(RenderSpec spec, OutputFormat format, string outputPath, string? audioPath) =>
        format switch
        {
            OutputFormat.Mp4 when audioPath is null =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "image2pipe", "-framerate", Invariant(spec.Fps), "-i", "pipe:0",
                "-c:v", "libx264", "-preset", "medium", "-crf", "20",
                "-pix_fmt", "yuv420p", "-movflags", "+faststart",
                "-f", "mp4", outputPath,
            ],

            OutputFormat.Mp4 when audioPath is not null =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "image2pipe", "-framerate", Invariant(spec.Fps), "-i", "pipe:0",
                "-i", audioPath,
                "-map", "0:v:0", "-map", "1:a:0",
                "-c:v", "libx264", "-preset", "medium", "-crf", "20",
                "-pix_fmt", "yuv420p",
                // apad досыпает тишину, -t режет ровно по длине видео: дорожки совпадают.
                "-c:a", "aac", "-b:a", "192k", "-af", "apad",
                "-t", Invariant(spec.DurationSeconds),
                "-movflags", "+faststart",
                "-f", "mp4", outputPath,
            ],

            OutputFormat.Webm when audioPath is null =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "image2pipe", "-framerate", Invariant(spec.Fps), "-i", "pipe:0",
                "-c:v", "libvpx-vp9", "-deadline", "realtime", "-cpu-used", "5",
                "-crf", "30", "-b:v", "0", "-pix_fmt", "yuv420p",
                "-f", "webm", outputPath,
            ],

            OutputFormat.Webm when audioPath is not null =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "image2pipe", "-framerate", Invariant(spec.Fps), "-i", "pipe:0",
                "-i", audioPath,
                "-map", "0:v:0", "-map", "1:a:0",
                "-c:v", "libvpx-vp9", "-deadline", "realtime", "-cpu-used", "5",
                "-crf", "30", "-b:v", "0", "-pix_fmt", "yuv420p",
                // apad + -t по длине видео: аудиодорожка совпадает с видео по длительности.
                "-c:a", "libopus", "-b:a", "128k", "-af", "apad",
                "-t", Invariant(spec.DurationSeconds),
                "-f", "webm", outputPath,
            ],

            OutputFormat.Gif =>
            [
                "-y", "-hide_banner", "-loglevel", "error",
                "-f", "image2pipe", "-framerate", Invariant(spec.Fps), "-i", "pipe:0",
                "-vf", $"fps={Invariant(spec.Fps)},split[s0][s1];[s0]palettegen=stats_mode=diff[p];[s1][p]paletteuse=dither=bayer:bayer_scale=5",
                "-loop", "0",
                "-f", "gif", outputPath,
            ],

            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null),
        };

    /// <summary>Аргументы проверки доступности: ffmpeg -version.</summary>
    public static IReadOnlyList<string> Version() => ["-hide_banner", "-version"];

    private static string Invariant(double value) =>
        value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Invariant(int value) =>
        value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

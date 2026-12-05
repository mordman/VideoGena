using System.Diagnostics;
using System.Globalization;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Encoding;

/// <summary>
/// Измерение длительности аудио через ffprobe:
/// ffprobe -v error -show_entries format=duration -of csv=p=0 &lt;файл&gt;.
/// </summary>
public sealed class FfprobeAudioProbe(
    IOptions<EncodingOptions> options,
    ILogger<FfprobeAudioProbe> logger) : IAudioProbe
{
    private readonly string _ffprobePath = string.IsNullOrWhiteSpace(options.Value.FfprobePath)
        ? "ffprobe"
        : options.Value.FfprobePath;

    public async Task<double> ProbeDurationAsync(AudioTrack audio, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audio);

        var extension = Path.GetExtension(audio.FileName);
        var tempFile = Path.Combine(Path.GetTempPath(), $"cssvideo-audio-{Guid.NewGuid():N}{extension}");
        try
        {
            await File.WriteAllBytesAsync(tempFile, audio.Content, cancellationToken);

            var startInfo = new ProcessStartInfo
            {
                FileName = _ffprobePath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-show_entries");
            startInfo.ArgumentList.Add("format=duration");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("csv=p=0");
            startInfo.ArgumentList.Add(tempFile);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Не удалось запустить процесс ffprobe.");

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            var stdout = await stdoutTask;
            if (process.ExitCode != 0)
            {
                var stderr = await stderrTask;
                throw new InvalidOperationException(
                    $"ffprobe завершился с кодом {process.ExitCode}: {Trim(stderr)}");
            }

            if (!double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration))
            {
                throw new InvalidOperationException($"ffprobe вернул нечисловую длительность: '{stdout.Trim()}'.");
            }

            logger.LogInformation("Длительность {FileName}: {Duration:0.###} с", audio.FileName, duration);
            return duration;
        }
        finally
        {
            TryDelete(tempFile);
        }
    }

    private static string Trim(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= 500 ? trimmed : trimmed[..500] + "…";
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Временный файл не удалось удалить — не критично.
        }
    }
}

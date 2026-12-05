using System.Diagnostics;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Encoding;

/// <summary>
/// Кодирование PNG-кадров в видео через внешний процесс ffmpeg:
/// кадры передаются в stdin как PNG-конвейер (image2pipe),
/// ffmpeg пишет во временный файл, затем файл копируется в целевой поток.
/// Звук (если передан) пишется во временный файл и подключается вторым входом;
/// apad + -shortest приводят его в точности к длине видеодорожки.
/// </summary>
public sealed class FfmpegVideoEncoder(
    IOptions<EncodingOptions> options,
    ILogger<FfmpegVideoEncoder> logger) : IVideoEncoder
{
    private readonly string _ffmpegPath = string.IsNullOrWhiteSpace(options.Value.FfmpegPath)
        ? "ffmpeg"
        : options.Value.FfmpegPath;

    public async Task EncodeAsync(
        IReadOnlyList<byte[]> pngFrames,
        RenderSpec spec,
        OutputFormat format,
        Stream destination,
        AudioTrack? audio = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pngFrames);
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(destination);
        if (pngFrames.Count == 0)
        {
            throw new ArgumentException("Список кадров пуст.", nameof(pngFrames));
        }

        if (audio is not null && format == OutputFormat.Gif)
        {
            throw new ArgumentException("GIF не поддерживает звуковую дорожку.", nameof(audio));
        }

        var extension = format.Extension();
        var tempFile = Path.Combine(Path.GetTempPath(), $"cssvideo-{Guid.NewGuid():N}.{extension}");
        var tempAudio = audio is null
            ? null
            : Path.Combine(Path.GetTempPath(), $"cssvideo-audio-{Guid.NewGuid():N}{Path.GetExtension(audio.FileName)}");
        try
        {
            if (tempAudio is not null)
            {
                await File.WriteAllBytesAsync(tempAudio, audio!.Content, cancellationToken);
            }

            var arguments = FfmpegArgumentBuilder.Build(spec, format, tempFile, tempAudio);
            await RunFfmpegAsync(pngFrames, arguments, cancellationToken);

            var size = new FileInfo(tempFile).Length;
            if (size == 0)
            {
                throw new InvalidOperationException("ffmpeg завершился без файла результата.");
            }

            await using var source = File.OpenRead(tempFile);
            await source.CopyToAsync(destination, 81920, cancellationToken);

            logger.LogInformation(
                "ffmpeg закодировал {FrameCount} кадров → {Bytes} байт ({Format}, звук: {HasAudio})",
                pngFrames.Count, size, format, audio is not null);
        }
        finally
        {
            TryDelete(tempFile);
            if (tempAudio is not null)
            {
                TryDelete(tempAudio);
            }
        }
    }

    public async Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var startInfo = CreateStartInfo(FfmpegArgumentBuilder.Version(), redirectStdout: true);
            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Не удалось запустить процесс ffmpeg.");

            var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                return new ComponentHealth(false, $"ffmpeg завершился с кодом {process.ExitCode}.");
            }

            var version = stdout.Split('\n', 2)[0].Trim();
            return new ComponentHealth(true, $"{version}");
        }
        catch (Exception ex)
        {
            return new ComponentHealth(false, $"ffmpeg недоступен ({_ffmpegPath}): {ex.Message}");
        }
    }

    private async Task RunFfmpegAsync(IReadOnlyList<byte[]> frames, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var startInfo = CreateStartInfo(arguments);
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Не удалось запустить процесс ffmpeg.");
        // stderr читаем параллельно, иначе при переполнении буфера ffmpeg заблокируется.
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            var stdin = process.StandardInput.BaseStream;
            foreach (var frame in frames)
            {
                await stdin.WriteAsync(frame, cancellationToken);
            }

            await stdin.FlushAsync(cancellationToken);
            stdin.Close();
        }
        catch (IOException)
        {
            // ffmpeg умер раньше, чем мы дописали кадры; код возврата и stderr ниже объяснят причину.
        }

        var stderr = await stderrTask;
        await process.WaitForExitAsync(cancellationToken);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"ffmpeg завершился с кодом {process.ExitCode}: {Trim(stderr)}");
        }
    }

    private ProcessStartInfo CreateStartInfo(IReadOnlyList<string> arguments, bool redirectStdout = false)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _ffmpegPath,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = redirectStdout,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    private static string Trim(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= 1000 ? trimmed : trimmed[..1000] + "…";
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

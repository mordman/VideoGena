using System.Diagnostics;
using System.Globalization;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Encoding;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Интеграционные тесты звука с реальными ffmpeg/ffprobe.
/// Пропускаются, если в окружении их нет.
/// Главная проверка: звук, переданный с шаблоном, mux'ится в видео
/// и его дорожка совпадает по длительности с видеодорожкой.
/// </summary>
public class AudioIntegrationTests : IDisposable
{
    // 2×2 красный PNG.
    private static byte[] PngFrame() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==");

    private readonly string? _ffprobePath = WavFile.FindFfprobe();
    private readonly FfprobeAudioProbe _probe;
    private readonly FfmpegVideoEncoder _encoder;

    public AudioIntegrationTests()
    {
        _probe = new FfprobeAudioProbe(
            Microsoft.Extensions.Options.Options.Create(new EncodingOptions()),
            NullLogger<FfprobeAudioProbe>.Instance);
        _encoder = new FfmpegVideoEncoder(
            Microsoft.Extensions.Options.Options.Create(new EncodingOptions()),
            NullLogger<FfmpegVideoEncoder>.Instance);
    }

    public void Dispose() => GC.SuppressFinalize(this);

    public static bool ToolsAvailable() =>
        FfmpegVideoEncoderIntegrationTests.FindFfmpeg() is not null && WavFile.FindFfprobe() is not null;

    // ---- ffprobe ----

    [Fact]
    public async Task ProbeDuration_Wav_ReturnsExactDuration()
    {
        if (WavFile.FindFfprobe() is null)
        {
            return; // ffprobe не установлен — пропускаем.
        }

        var wav = WavFile.Sine(2.5);

        var duration = await _probe.ProbeDurationAsync(new AudioTrack(wav, "sine.wav", 0));

        Assert.InRange(duration, 2.49, 2.51);
    }

    [Fact]
    public async Task ProbeDuration_CorruptFile_Throws()
    {
        if (WavFile.FindFfprobe() is null)
        {
            return;
        }

        var corrupt = "не звук"u8.ToArray();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _probe.ProbeDurationAsync(new AudioTrack(corrupt, "corrupt.wav", 0)));
    }

    // ---- Муксинг звука: главная проверка «звук соответствует видео» ----

    [Fact]
    public async Task EncodeAsync_Mp4WithAudio_HasSyncedAudioTrack()
    {
        if (!ToolsAvailable())
        {
            return;
        }

        // Видео: 30 кадров @ 15 fps = 2.0 c. Звук: 1.4 c — короче видео.
        var spec = RenderSpec.Create(64, 64, 15, 2);
        var audio = new AudioTrack(WavFile.Sine(1.4), "sine.wav", 1.4);

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(Enumerable.Range(0, 30).Select(_ => PngFrame()).ToList(), spec, OutputFormat.Mp4, output, audio);

        var (videoDuration, audioDuration, audioCodec) = await InspectAsync(output.ToArray());

        Assert.Equal("aac", audioCodec);
        // Видеодорожка — ровно 2.0 с.
        Assert.InRange(videoDuration, 1.95, 2.05);
        // Аудиодорожка приведена к длине видео (apad + -shortest): 2.0 c с допуском на кодек.
        Assert.InRange(audioDuration, 1.9, 2.1);
    }

    [Fact]
    public async Task EncodeAsync_Mp4WithLongerAudio_TrimsToVideoLength()
    {
        if (!ToolsAvailable())
        {
            return;
        }

        // Видео: 1.0 c. Звук: 3.0 c — длиннее видео.
        var spec = RenderSpec.Create(64, 64, 10, 1);
        var audio = new AudioTrack(WavFile.Sine(3.0), "sine.wav", 3.0);

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(Enumerable.Range(0, 10).Select(_ => PngFrame()).ToList(), spec, OutputFormat.Mp4, output, audio);

        var (videoDuration, audioDuration, _) = await InspectAsync(output.ToArray());

        // Обе дорожки — длина видео, звук обрезан.
        Assert.InRange(videoDuration, 0.95, 1.05);
        Assert.InRange(audioDuration, 0.9, 1.1);
    }

    [Fact]
    public async Task EncodeAsync_WebmWithAudio_HasOpusTrack()
    {
        if (!ToolsAvailable())
        {
            return;
        }

        var spec = RenderSpec.Create(64, 64, 10, 1);
        var audio = new AudioTrack(WavFile.Sine(1.0), "sine.wav", 1.0);

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(Enumerable.Range(0, 10).Select(_ => PngFrame()).ToList(), spec, OutputFormat.Webm, output, audio);

        var (videoDuration, audioDuration, audioCodec) = await InspectAsync(output.ToArray());

        Assert.Equal("opus", audioCodec);
        Assert.InRange(videoDuration, 0.9, 1.1);
        Assert.InRange(audioDuration, 0.85, 1.15);
    }

    [Fact]
    public async Task EncodeAsync_GifWithAudio_Rejected()
    {
        if (!ToolsAvailable())
        {
            return;
        }

        var spec = RenderSpec.Create(64, 64, 10, 1);
        var audio = new AudioTrack(WavFile.Sine(1.0), "sine.wav", 1.0);

        await using var output = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _encoder.EncodeAsync([PngFrame()], spec, OutputFormat.Gif, output, audio));
    }

    [Fact]
    public async Task EncodeAsync_WithoutAudio_HasNoAudioTrack()
    {
        if (!ToolsAvailable())
        {
            return;
        }

        var spec = RenderSpec.Create(64, 64, 10, 1);

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(Enumerable.Range(0, 10).Select(_ => PngFrame()).ToList(), spec, OutputFormat.Mp4, output);

        var (_, audioDuration, audioCodec) = await InspectAsync(output.ToArray());

        Assert.Null(audioCodec);
        Assert.Equal(0, audioDuration);
    }

    /// <summary>ffprobe -show_streams: длительности видео/аудио и аудиокодек.</summary>
    private async Task<(double VideoDuration, double AudioDuration, string? AudioCodec)> InspectAsync(byte[] video)
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"cssvideo-inspect-{Guid.NewGuid():N}.mp4");
        try
        {
            await File.WriteAllBytesAsync(tempFile, video);

            var startInfo = new ProcessStartInfo
            {
                FileName = _ffprobePath!,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add("-v");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-show_entries");
            startInfo.ArgumentList.Add("stream=codec_name,codec_type,duration:format=duration");
            startInfo.ArgumentList.Add("-of");
            startInfo.ArgumentList.Add("csv=p=0");
            startInfo.ArgumentList.Add(tempFile);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Не удалось запустить ffprobe.");
            var stdout = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.Equal(0, process.ExitCode);

            double videoDuration = 0, audioDuration = 0, formatDuration = 0;
            string? audioCodec = null;
            foreach (var line in stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split(',');
                if (parts.Length < 2)
                {
                    // Строка формата: "1.008000" (длительность контейнера).
                    if (double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var format))
                    {
                        formatDuration = format;
                    }

                    continue;
                }

                // csv=p=0 → "codec_name,codec_type,duration" (в порядке show_entries).
                var codecName = parts[0];
                var codecType = parts[1];
                var duration = parts.Length > 2 && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
                    ? d
                    : 0;
                if (codecType == "video")
                {
                    videoDuration = duration;
                }
                else if (codecType == "audio")
                {
                    audioDuration = duration;
                    audioCodec = codecName;
                }
            }

            // Matroska/webm не отдаёт длительность потока — используем контейнерную.
            if (audioDuration == 0 && audioCodec is not null && formatDuration > 0)
            {
                audioDuration = formatDuration;
            }

            if (videoDuration == 0 && formatDuration > 0)
            {
                videoDuration = formatDuration;
            }

            return (videoDuration, audioDuration, audioCodec);
        }
        finally
        {
            try
            {
                File.Delete(tempFile);
            }
            catch (IOException)
            {
            }
        }
    }
}

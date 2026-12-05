using System.Text;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Encoding;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Интеграционный тест реального ffmpeg. Пропускается, если ffmpeg не установлен.
/// </summary>
public class FfmpegVideoEncoderIntegrationTests : IDisposable
{
    // 2×2 красный PNG (чётные размеры обязательны для yuv420p).
    private static byte[] PngFrame() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==");

    private readonly string _ffmpegPath;
    private readonly FfmpegVideoEncoder _encoder;

    public FfmpegVideoEncoderIntegrationTests()
    {
        _ffmpegPath = FindFfmpeg() ?? "ffmpeg";
        _encoder = new FfmpegVideoEncoder(
            Microsoft.Extensions.Options.Options.Create(new EncodingOptions { FfmpegPath = _ffmpegPath }),
            NullLogger<FfmpegVideoEncoder>.Instance);
    }

    public void Dispose() => GC.SuppressFinalize(this);

    public static string? FindFfmpeg()
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(dir, "ffmpeg");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private RenderSpec Spec() => RenderSpec.Create(64, 64, 5, 1);

    [Fact]
    public async Task CheckHealth_FfmpegAvailable_ReportsVersion()
    {
        if (FindFfmpeg() is null)
        {
            return; // ffmpeg не установлен в окружении — пропускаем.
        }

        var health = await _encoder.CheckHealthAsync();

        Assert.True(health.Ok);
        Assert.Contains("ffmpeg", health.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task EncodeAsync_Mp4_WritesValidFile()
    {
        if (FindFfmpeg() is null)
        {
            return;
        }

        var frames = Enumerable.Range(0, 5).Select(_ => PngFrame()).ToList();

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(frames, Spec(), OutputFormat.Mp4, output);

        Assert.True(output.Length > 100);
        var bytes = output.ToArray();
        AssertMp4(bytes);
    }

    [Fact]
    public async Task EncodeAsync_Webm_WritesValidFile()
    {
        if (FindFfmpeg() is null)
        {
            return;
        }

        var frames = Enumerable.Range(0, 3).Select(_ => PngFrame()).ToList();

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(frames, Spec(), OutputFormat.Webm, output);

        Assert.True(output.Length > 100);
        // WebM — контейнер EBML: байты 0x1A 45 DF A3.
        Assert.Equal(0x1A, output.ToArray()[0]);
        Assert.Equal(0x45, output.ToArray()[1]);
    }

    [Fact]
    public async Task EncodeAsync_Gif_WritesValidFile()
    {
        if (FindFfmpeg() is null)
        {
            return;
        }

        var frames = Enumerable.Range(0, 3).Select(_ => PngFrame()).ToList();

        await using var output = new MemoryStream();
        await _encoder.EncodeAsync(frames, Spec(), OutputFormat.Gif, output);

        Assert.True(output.Length > 50);
        var header = System.Text.Encoding.ASCII.GetString(output.ToArray(), 0, 3);
        Assert.Equal("GIF", header);
    }

    [Fact]
    public async Task EncodeAsync_EmptyFrames_Throws()
    {
        if (FindFfmpeg() is null)
        {
            return;
        }

        await using var output = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _encoder.EncodeAsync([], Spec(), OutputFormat.Mp4, output));
    }

    [Fact]
    public async Task EncodeAsync_CorruptPng_FailsWithFfmpegError()
    {
        if (FindFfmpeg() is null)
        {
            return;
        }

        var corrupt = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x00, 0x00 }; // битая подпись PNG
        await using var output = new MemoryStream();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _encoder.EncodeAsync([corrupt], Spec(), OutputFormat.Mp4, output));

        Assert.Contains("ffmpeg", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertMp4(byte[] bytes)
    {
        // MP4: байты 4–7 — "ftyp".
        Assert.True(bytes.Length > 12);
        Assert.Equal("ftyp", System.Text.Encoding.ASCII.GetString(bytes, 4, 4));
    }
}

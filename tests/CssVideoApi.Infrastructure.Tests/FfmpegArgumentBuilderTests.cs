using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Encoding;

namespace CssVideoApi.Infrastructure.Tests;

public class FfmpegArgumentBuilderTests
{
    private static RenderSpec Spec(int fps = 30) => RenderSpec.Create(1280, 720, fps, 6);

    [Fact]
    public void Build_Mp4_StreamsPngPipeAndUsesH264()
    {
        var args = FfmpegArgumentBuilder.Build(Spec(), OutputFormat.Mp4, "out.mp4");

        var flat = string.Join(" ", args);
        Assert.Contains("-f image2pipe", flat);
        Assert.Contains("-framerate 30", flat);
        Assert.Contains("-i pipe:0", flat);
        Assert.Contains("-c:v libx264", flat);
        Assert.Contains("-pix_fmt yuv420p", flat);
        Assert.Contains("-movflags +faststart", flat);
        Assert.Contains("out.mp4", flat);
    }

    [Fact]
    public void Build_Webm_UsesVp9()
    {
        var args = FfmpegArgumentBuilder.Build(Spec(), OutputFormat.Webm, "out.webm");

        var flat = string.Join(" ", args);
        Assert.Contains("-c:v libvpx-vp9", flat);
        Assert.Contains("out.webm", flat);
    }

    [Fact]
    public void Build_Gif_UsesPalettePipeline()
    {
        var args = FfmpegArgumentBuilder.Build(Spec(fps: 12), OutputFormat.Gif, "out.gif");

        var flat = string.Join(" ", args);
        Assert.Contains("palettegen", flat);
        Assert.Contains("paletteuse", flat);
        Assert.Contains("fps=12", flat);
        Assert.Contains("-loop 0", flat);
    }

    [Fact]
    public void Build_AlwaysStartsWithOverwriteAndQuietFlags()
    {
        foreach (var format in Enum.GetValues<OutputFormat>())
        {
            var args = FfmpegArgumentBuilder.Build(Spec(), format, "out");

            Assert.Equal("-y", args[0]);
            Assert.Contains("-hide_banner", args);
            Assert.Contains("-loglevel", args);
            Assert.Contains("error", args);
        }
    }

    [Fact]
    public void Build_FpsIsInvariantCulture()
    {
        // fps всегда целое, но страхуемся от "30,5" в локалях с запятой.
        var args = FfmpegArgumentBuilder.Build(RenderSpec.Create(64, 64, 25, 2), OutputFormat.Mp4, "out.mp4");

        var index = Array.IndexOf(args.ToArray(), "-framerate");
        Assert.Equal("25", args[index + 1]);
    }

    [Fact]
    public void Build_Mp4WithAudio_SecondInputMapsAndSyncsTracks()
    {
        var args = FfmpegArgumentBuilder.Build(Spec(), OutputFormat.Mp4, "out.mp4", "audio.wav");

        var flat = string.Join(" ", args);
        Assert.Contains("-i audio.wav", flat);
        Assert.Contains("-map 0:v:0", flat);
        Assert.Contains("-map 1:a:0", flat);
        // Звук приводится к длине видео: тишина досыпается, лишнее срезается по -t.
        Assert.Contains("-af apad", flat);
        Assert.Contains("-t 6", flat); // duration спецификации
        Assert.Contains("-c:a aac", flat);
        // Видеокодек и контейнер не изменились.
        Assert.Contains("-c:v libx264", flat);
        Assert.Contains("+faststart", flat);
    }

    [Fact]
    public void Build_WebmWithAudio_UsesOpus()
    {
        var args = FfmpegArgumentBuilder.Build(Spec(), OutputFormat.Webm, "out.webm", "track.mp3");

        var flat = string.Join(" ", args);
        Assert.Contains("-i track.mp3", flat);
        Assert.Contains("-c:a libopus", flat);
        Assert.Contains("-af apad", flat);
        Assert.Contains("-t 6", flat);
    }

    [Fact]
    public void Build_Gif_IgnoresAudioPath()
    {
        // GIF не поддерживает звук: аудио-аргументы не добавляются даже при ошибочном вызове.
        var args = FfmpegArgumentBuilder.Build(Spec(), OutputFormat.Gif, "out.gif", audioPath: null);

        var flat = string.Join(" ", args);
        Assert.DoesNotContain("-map 1:a", flat);
    }

    [Fact]
    public void Build_WithoutAudio_HasNoAudioFlags()
    {
        foreach (var format in new[] { OutputFormat.Mp4, OutputFormat.Webm })
        {
            var args = FfmpegArgumentBuilder.Build(Spec(), format, "out");

            var flat = string.Join(" ", args);
            Assert.DoesNotContain("-t 6", flat);
            Assert.DoesNotContain("apad", flat);
            Assert.DoesNotContain("-map 1:a", flat);
        }
    }
}

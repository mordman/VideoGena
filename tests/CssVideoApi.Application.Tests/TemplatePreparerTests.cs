using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.ValueObjects;
using Moq;

namespace CssVideoApi.Application.Tests;

public class TemplatePreparerTests
{
    private readonly Mock<ITemplateComposer> _composer = new();
    private readonly Mock<IAudioProbe> _audioProbe = new();
    private readonly TemplatePreparer _preparer;

    public TemplatePreparerTests()
    {
        _composer
            .Setup(c => c.Compose(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<RenderSpec>()))
            .Returns((string html, string? _, RenderSpec _) => html + "<!-- composed -->");
        _preparer = new TemplatePreparer(_composer.Object, _audioProbe.Object);
    }

    private static TemplateRenderInput Input(
        string template = "<html><body>{{title}}</body></html>",
        double? duration = null,
        string format = "mp4",
        (byte[] Content, string FileName)? audio = null) => new()
    {
        TemplateHtml = template,
        DataJson = null,
        Settings = new TemplateSettingsDto { Duration = duration, Format = format },
        Audio = audio,
    };

    [Fact]
    public async Task PrepareAsync_ValidTemplate_ReturnsDefaultsAndComposedHtml()
    {
        var prepared = await _preparer.PrepareAsync(Input());

        Assert.Equal(1280, prepared.Spec.Width);
        Assert.Equal(720, prepared.Spec.Height);
        Assert.Equal(30, prepared.Spec.Fps);
        Assert.Equal(TemplatePreparer.DefaultDurationSeconds, prepared.Spec.DurationSeconds);
        Assert.Equal(OutputFormat.Mp4, prepared.Format);
        Assert.Null(prepared.Audio);
        Assert.EndsWith("<!-- composed -->", prepared.Html);
        _composer.Verify(c => c.Compose(Input().TemplateHtml, null, It.IsAny<RenderSpec>()), Times.Once);
    }

    [Fact]
    public async Task PrepareAsync_SettingsApplied()
    {
        var prepared = await _preparer.PrepareAsync(new TemplateRenderInput
        {
            TemplateHtml = "<html></html>",
            Settings = new TemplateSettingsDto { Width = 1920, Height = 1080, Fps = 25, Duration = 4, Format = "webm" },
        });

        Assert.Equal(1920, prepared.Spec.Width);
        Assert.Equal(1080, prepared.Spec.Height);
        Assert.Equal(25, prepared.Spec.Fps);
        Assert.Equal(4, prepared.Spec.DurationSeconds);
        Assert.Equal(OutputFormat.Webm, prepared.Format);
    }

    [Fact]
    public async Task PrepareAsync_AudioWithoutDuration_TakesAudioDurationRoundedUpToFrame()
    {
        _audioProbe.Setup(p => p.ProbeDurationAsync(It.IsAny<AudioTrack>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2.97); // 30 fps → 90 кадров → 3.0 с

        var prepared = await _preparer.PrepareAsync(Input(audio: ([1, 2, 3], "jingle.wav")));

        Assert.Equal(3.0, prepared.Spec.DurationSeconds);
        Assert.Equal(90, prepared.Spec.FrameCount);
        Assert.NotNull(prepared.Audio);
        Assert.Equal(2.97, prepared.Audio!.DurationSeconds);
    }

    [Fact]
    public async Task PrepareAsync_AudioWithExplicitDuration_DurationWins()
    {
        _audioProbe.Setup(p => p.ProbeDurationAsync(It.IsAny<AudioTrack>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(10.0); // звук длиннее видео

        var prepared = await _preparer.PrepareAsync(Input(duration: 2, audio: ([1], "jingle.mp3")));

        // Явная duration приоритетнее — apad/-shortest приведут звук к длине видео.
        Assert.Equal(2, prepared.Spec.DurationSeconds);
        Assert.Equal(10.0, prepared.Audio!.DurationSeconds);
    }

    [Fact]
    public async Task PrepareAsync_GifWithAudio_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(format: "gif", audio: ([1], "jingle.wav"))));

        Assert.Contains(ex.Errors, e => e.Contains("GIF"));
    }

    [Theory]
    [InlineData("flac")]
    [InlineData("ogg")]
    public async Task PrepareAsync_UnsupportedAudioExtension_Rejected(string extension)
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(audio: ([1], $"jingle.{extension}"))));

        Assert.Contains(ex.Errors, e => e.Contains(extension));
    }

    [Fact]
    public async Task PrepareAsync_UnknownFormat_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(format: "avi")));

        Assert.Contains(ex.Errors, e => e.Contains("avi"));
    }

    [Fact]
    public async Task PrepareAsync_EmptyTemplate_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(template: "   ")));

        Assert.Contains(ex.Errors, e => e.Contains("template"));
    }

    [Fact]
    public async Task PrepareAsync_BadDataJson_Rejected()
    {
        var input = new TemplateRenderInput
        {
            TemplateHtml = "<html></html>",
            DataJson = "{не-json",
            Settings = new TemplateSettingsDto(),
        };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _preparer.PrepareAsync(input));

        Assert.Contains(ex.Errors, e => e.Contains("data"));
    }

    [Fact]
    public async Task PrepareAsync_ArrayRootDataJson_Rejected()
    {
        var input = new TemplateRenderInput
        {
            TemplateHtml = "<html></html>",
            DataJson = "[1,2,3]",
            Settings = new TemplateSettingsDto(),
        };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _preparer.PrepareAsync(input));

        Assert.Contains(ex.Errors, e => e.Contains("объект"));
    }

    [Fact]
    public async Task PrepareAsync_OddWidth_Rejected()
    {
        var input = new TemplateRenderInput
        {
            TemplateHtml = "<html></html>",
            Settings = new TemplateSettingsDto { Width = 1281 },
        };

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _preparer.PrepareAsync(input));

        Assert.Contains(ex.Errors, e => e.Contains("width"));
    }

    [Fact]
    public async Task PrepareAsync_AudioProbeFails_RejectedWithFileName()
    {
        _audioProbe.Setup(p => p.ProbeDurationAsync(It.IsAny<AudioTrack>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("битый файл"));

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(audio: ([1], "jingle.wav"))));

        Assert.Contains(ex.Errors, e => e.Contains("jingle.wav"));
    }

    [Fact]
    public async Task PrepareAsync_AudioLongerThanLimits_Rejected()
    {
        _audioProbe.Setup(p => p.ProbeDurationAsync(It.IsAny<AudioTrack>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(120.0); // 120 c > лимита 60 c

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _preparer.PrepareAsync(Input(audio: ([1], "long.wav"))));

        Assert.Contains(ex.Errors, e => e.Contains("звук"));
    }
}

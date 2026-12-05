using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using Moq;

namespace CssVideoApi.Application.Tests;

public class PreviewServiceTests
{
    private readonly Mock<IFrameRenderer> _renderer = new();
    private readonly PreviewService _service;

    public PreviewServiceTests()
    {
        _service = new PreviewService(new ScriptResolver(new Mock<IScenarioRepository>().Object, new VideoScriptValidator()), _renderer.Object);
    }

    [Fact]
    public async Task RenderPreviewAsync_ValidTime_DelegatesToRenderer()
    {
        var png = new byte[] { 1, 2, 3 };
        _renderer
            .Setup(r => r.RenderFrameAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), 1.5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(png);

        var result = await _service.RenderPreviewAsync(new PreviewRequest { Script = TestDto.ValidScript(), T = 1.5 });

        Assert.Equal(png, result);
    }

    [Fact]
    public async Task RenderPreviewAsync_TooLateTime_ClampsToLastFrame()
    {
        // duration = 6 c → последний кадр t = 6 − 1/30.
        _renderer
            .Setup(r => r.RenderFrameAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), It.IsAny<double>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 9 });

        await _service.RenderPreviewAsync(new PreviewRequest { Script = TestDto.ValidScript(), T = 6 });

        _renderer.Verify(
            r => r.RenderFrameAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), 6 - 1.0 / 30, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RenderPreviewAsync_NegativeTime_ThrowsValidation()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            _service.RenderPreviewAsync(new PreviewRequest { Script = TestDto.ValidScript(), T = -0.5 }));

        Assert.Contains(ex.Errors, e => e.Contains("t"));
    }

    [Fact]
    public async Task RenderPreviewAsync_TimeBeyondDuration_ThrowsValidation()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            _service.RenderPreviewAsync(new PreviewRequest { Script = TestDto.ValidScript(), T = 6.1 }));

        Assert.Contains(ex.Errors, e => e.Contains("t"));
    }

    [Fact]
    public async Task RenderPreviewAsync_DefaultTime_IsZero()
    {
        _renderer
            .Setup(r => r.RenderFrameAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), 0, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 1 });

        var result = await _service.RenderPreviewAsync(new PreviewRequest { Script = TestDto.ValidScript() });

        Assert.Single(result);
    }
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Services;
using Moq;

namespace CssVideoApi.Application.Tests;

public class HealthServiceTests
{
    private readonly Mock<IFrameRenderer> _renderer = new();
    private readonly Mock<IVideoEncoder> _encoder = new();
    private readonly Mock<IVideoStorage> _storage = new();
    private readonly Mock<IClock> _clock = new();

    [Fact]
    public async Task GetReportAsync_AllComponentsOk_StatusOk()
    {
        _renderer.Setup(r => r.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(true, "Chromium готов"));
        _encoder.Setup(e => e.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(true, "ffmpeg version 7.1"));
        _storage.Setup(s => s.IsWritableAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var report = await CreateService().GetReportAsync();

        Assert.Equal("ok", report.Status);
        Assert.Equal(3, report.Checks.Count);
        Assert.All(report.Checks, c => Assert.True(c.Ok));
    }

    [Fact]
    public async Task GetReportAsync_EncoderBroken_StatusDegraded()
    {
        _renderer.Setup(r => r.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(true, "ok"));
        _encoder.Setup(e => e.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(false, "ffmpeg не найден"));
        _storage.Setup(s => s.IsWritableAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var report = await CreateService().GetReportAsync();

        Assert.Equal("degraded", report.Status);
        var encoder = report.Checks.Single(c => c.Name == "encoder");
        Assert.False(encoder.Ok);
        Assert.Contains("ffmpeg", encoder.Detail);
    }

    [Fact]
    public async Task GetReportAsync_StorageReadOnly_StatusDegraded()
    {
        _renderer.Setup(r => r.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(true, "ok"));
        _encoder.Setup(e => e.CheckHealthAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ComponentHealth(true, "ok"));
        _storage.Setup(s => s.IsWritableAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var report = await CreateService().GetReportAsync();

        Assert.Equal("degraded", report.Status);
        Assert.False(report.Checks.Single(c => c.Name == "storage").Ok);
    }

    private HealthService CreateService() =>
        new(_renderer.Object, _encoder.Object, _storage.Object, new AppRuntimeInfo(_clock.Object), _clock.Object);
}

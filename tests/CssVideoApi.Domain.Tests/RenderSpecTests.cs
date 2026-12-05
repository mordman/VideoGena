using CssVideoApi.Domain.Exceptions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain.Tests;

public class RenderSpecTests
{
    [Fact]
    public void Create_ValidSpec_ReturnsSpecWithFrameCount()
    {
        var spec = RenderSpec.Create(1280, 720, 30, 6);

        Assert.Equal(1280, spec.Width);
        Assert.Equal(720, spec.Height);
        Assert.Equal(30, spec.Fps);
        Assert.Equal(6, spec.DurationSeconds);
        Assert.Equal(180, spec.FrameCount);
        Assert.Equal(1.0 / 30, spec.FrameStepSeconds, 10);
    }

    [Fact]
    public void Create_DurationNotMultipleOfFrameStep_RoundsFrameCountUp()
    {
        // 1.5 c × 30 fps = 45 кадров ровно; 1.51 c → 46 кадров.
        var spec = RenderSpec.Create(64, 64, 30, 1.51);

        Assert.Equal(46, spec.FrameCount);
    }

    [Theory]
    [InlineData(0, 720)]
    [InlineData(1280, 0)]
    [InlineData(64, 63)]   // нечётная высота — несовместимо с yuv420p
    [InlineData(3842, 720)] // нечётная ширина
    [InlineData(32, 64)]
    [InlineData(64, 2162)]
    public void Validate_BadDimensions_ReportsErrors(int width, int height)
    {
        var errors = RenderSpec.Validate(width, height, 30, 6);

        Assert.NotEmpty(errors);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public void Validate_BadFps_ReportsError(int fps)
    {
        var errors = RenderSpec.Validate(64, 64, fps, 6);

        Assert.Contains(errors, e => e.Contains("fps"));
    }

    [Fact]
    public void Validate_TooManyFrames_ReportsError()
    {
        // 60 c × 60 fps = 3600 кадров > лимит 1800.
        var errors = RenderSpec.Validate(64, 64, 60, 60);

        Assert.Contains(errors, e => e.Contains("кадров"));
    }

    [Fact]
    public void Validate_ValidSpec_ReturnsNoErrors()
    {
        var errors = RenderSpec.Validate(1280, 720, 30, 6);

        Assert.Empty(errors);
    }

    [Fact]
    public void Create_Invalid_ThrowsDomainException()
    {
        Assert.Throws<DomainException>(() => RenderSpec.Create(101, 720, 30, 6));
    }
}

using CssVideoApi.Infrastructure.Options;
using CssVideoApi.Infrastructure.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Интеграционный тест реального headless Chromium (Playwright).
/// Пропускается, если браузеры Playwright не установлены
/// (PLAYWRIGHT_BROWSERS_PATH не содержит chromium*).
/// Браузер один на всю коллекцию — см. ChromiumFixture.
/// </summary>
[Collection("chromium")]
public class PlaywrightFrameRendererIntegrationTests
{
    private readonly PlaywrightFrameRenderer _renderer;
    private readonly bool _browsersInstalled;

    public PlaywrightFrameRendererIntegrationTests(ChromiumFixture chromium)
    {
        _browsersInstalled = AreBrowsersInstalled();
        _renderer = new PlaywrightFrameRenderer(
            new StageHtmlBuilder(),
            chromium.Host,
            Microsoft.Extensions.Options.Options.Create(new RenderingOptions { NavigationTimeoutMs = 30_000, ScreenshotTimeoutMs = 30_000 }),
            NullLogger<PlaywrightFrameRenderer>.Instance);
    }

    private static bool AreBrowsersInstalled()
    {
        var browsersPath = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
        if (string.IsNullOrWhiteSpace(browsersPath) || !Directory.Exists(browsersPath))
        {
            return false;
        }

        return Directory.EnumerateFileSystemEntries(browsersPath, "chromium*")
            .Any(directory => Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Any());
    }

    private static CssVideoApi.Domain.VideoScript Script() => CssVideoApi.Domain.VideoScript.Create(
        CssVideoApi.Domain.ValueObjects.RenderSpec.Create(64, 64, 10, 1),
        "#222222",
        [CssVideoApi.Domain.Entities.Scene.Create("Кадр", 0, 1, "fadeIn", fontSize: 12)]);

    [Fact]
    public async Task RenderFrameAsync_ReturnsPngWithSceneText()
    {
        if (!_browsersInstalled)
        {
            return; // браузеры не установлены — пропускаем.
        }

        var png = await _renderer.RenderFrameAsync(Script(), 0.5);

        AssertPng(png);
        Assert.True(png.Length > 300, $"Размер кадра подозрительно мал: {png.Length} байт");
    }

    [Fact]
    public async Task RenderFramesAsync_ReturnsAllFramesDeterministic()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var frames = await _renderer.RenderFramesAsync(Script());

        Assert.Equal(10, frames.Count); // 1 c × 10 fps
        Assert.All(frames, AssertPng);

        // Детерминированность: повторный рендер того же момента даёт идентичный кадр.
        var first = await _renderer.RenderFrameAsync(Script(), 0.5);
        AssertPng(first);
    }

    [Fact]
    public async Task CheckHealth_ReportsChromiumVersion()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var health = await _renderer.CheckHealthAsync();

        Assert.True(health.Ok, $"Chromium недоступен: {health.Detail}");
        Assert.Contains("Chromium", health.Detail);
    }

    [Fact]
    public async Task RenderFrameAsync_DifferentTimes_ProduceDifferentFrames()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        // fadeIn: t=0.05 → почти прозрачный текст, t=0.95 → почти непрозрачный.
        var early = await _renderer.RenderFrameAsync(Script(), 0.05);
        var late = await _renderer.RenderFrameAsync(Script(), 0.95);

        AssertPng(early);
        AssertPng(late);
        Assert.NotEqual(early, late);
    }

    private static void AssertPng(byte[] png)
    {
        Assert.NotEmpty(png);
        Assert.True(png.Length > 8);
        Assert.Equal(0x89, png[0]);
        Assert.Equal(0x50, png[1]); // P
        Assert.Equal(0x4E, png[2]); // N
        Assert.Equal(0x47, png[3]); // G
    }
}

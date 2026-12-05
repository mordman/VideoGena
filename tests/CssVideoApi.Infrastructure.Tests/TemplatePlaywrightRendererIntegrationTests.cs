using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Options;
using CssVideoApi.Infrastructure.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Интеграционный тест рендера HTML-шаблонов реальным headless Chromium.
/// Пропускается, если браузеры Playwright не установлены.
/// Браузер один на всю коллекцию — см. ChromiumFixture.
/// </summary>
[Collection("chromium")]
public class TemplatePlaywrightRendererIntegrationTests
{
    private readonly TemplatePlaywrightRenderer _renderer;
    private readonly TemplateComposer _composer = new();
    private readonly bool _browsersInstalled;

    public TemplatePlaywrightRendererIntegrationTests(ChromiumFixture chromium)
    {
        _browsersInstalled = AreBrowsersInstalled();
        _renderer = new TemplatePlaywrightRenderer(
            chromium.Host,
            Microsoft.Extensions.Options.Options.Create(new RenderingOptions { NavigationTimeoutMs = 30_000, ScreenshotTimeoutMs = 30_000 }),
            NullLogger<TemplatePlaywrightRenderer>.Instance);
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

    private static RenderSpec Spec() => RenderSpec.Create(64, 64, 10, 1);

    private const string CssAnimatedTemplate = """
        <!DOCTYPE html>
        <html>
        <head>
        <style>
          body { margin: 0; background: #333; }
          .box { width: 100%; height: 100%; display: flex; align-items: center;
                 justify-content: center; color: #fff; font-size: 12px; font-family: sans-serif; }
          .title { opacity: 0; animation: reveal 1s ease forwards; }
          @keyframes reveal { from { opacity: 0; transform: translateY(20px) } to { opacity: 1; transform: translateY(0) } }
        </style>
        </head>
        <body><div class="box"><div class="title">{{title}}</div></div></body>
        </html>
        """;

    private const string CustomSeekTemplate = """
        <!DOCTYPE html>
        <html>
        <head>
        <style>
          body { margin: 0; background: #333; }
          #bar { width: 100%; height: 12px; background: #4ade80; transform-origin: left; }
        </style>
        </head>
        <body><div>Собственный __seek</div><div id="bar"></div>
        <script>
          window.__seek = function (t) {
            // Индикатор растёт от 0 до 100% по локальному прогрессу.
            var progress = Math.max(0, Math.min(1, t / window.__duration));
            document.getElementById('bar').style.transform = 'scaleX(' + progress + ')';
            document.title = 't=' + t;
          };
        </script>
        </body>
        </html>
        """;

    [Fact]
    public async Task RenderFrameAsync_CssTemplate_GenericSeekProducesPng()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var html = _composer.Compose(CssAnimatedTemplate, """{"title":"Шаблон"}""", Spec());

        var png = await _renderer.RenderFrameAsync(html, Spec(), 0.9);

        AssertPng(png);
        Assert.True(png.Length > 300, $"Кадр подозрительно мал: {png.Length}");
    }

    [Fact]
    public async Task RenderFramesAsync_AllFramesRendered()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var html = _composer.Compose(CssAnimatedTemplate, null, Spec());

        var frames = await _renderer.RenderFramesAsync(html, Spec());

        Assert.Equal(Spec().FrameCount, frames.Count);
        Assert.All(frames, AssertPng);
    }

    [Fact]
    public async Task RenderFrameAsync_DifferentTimes_AnimationProgresses()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var html = _composer.Compose(CssAnimatedTemplate, null, Spec());

        var early = await _renderer.RenderFrameAsync(html, Spec(), 0.05);
        var late = await _renderer.RenderFrameAsync(html, Spec(), 0.95);

        Assert.NotEqual(early, late);
    }

    [Fact]
    public async Task RenderFrameAsync_CustomSeekTemplate_TemplateControlsTimeline()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var html = _composer.Compose(CustomSeekTemplate, null, Spec());

        var empty = await _renderer.RenderFrameAsync(html, Spec(), 0);
        var full = await _renderer.RenderFrameAsync(html, Spec(), 0.99);

        Assert.NotEqual(empty, full);
    }

    [Fact]
    public async Task RenderFrameAsync_DataSubstituted()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var html = _composer.Compose("{{missing}}<div>{{title}}</div>", """{"title":"данные"}""", Spec());

        // Шаблон без <html> тоже рендерится фрагментом.
        var png = await _renderer.RenderFrameAsync(html, Spec(), 0);

        AssertPng(png);
    }

    [Fact]
    public async Task CheckHealth_ReportsChromium()
    {
        if (!_browsersInstalled)
        {
            return;
        }

        var health = await _renderer.CheckHealthAsync();

        Assert.True(health.Ok, health.Detail);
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

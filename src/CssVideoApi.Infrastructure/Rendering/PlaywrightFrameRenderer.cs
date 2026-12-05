using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// Детерминированный рендер кадров через headless Chromium (Playwright):
/// страница со сценой, window.__seek(t) ставит таймлайн в точное время,
/// скриншот — кадр. Эквивалент "Способа Б" (timecut) из руководства, но на сервере.
/// </summary>
public sealed class PlaywrightFrameRenderer(
    StageHtmlBuilder htmlBuilder,
    PlaywrightBrowserHost browserHost,
    IOptions<RenderingOptions> options,
    ILogger<PlaywrightFrameRenderer> logger) : IFrameRenderer
{
    private readonly RenderingOptions _options = options.Value;

    private readonly SemaphoreSlim _renderGate = new(1, 1);

    public async Task<IReadOnlyList<byte[]>> RenderFramesAsync(VideoScript script, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(script);

        var frames = new List<byte[]>(script.Spec.FrameCount);

        await _renderGate.WaitAsync(cancellationToken);
        try
        {
            var browser = await browserHost.GetBrowserAsync(cancellationToken);
            var page = await CreatePageAsync(browser, script);
            try
            {
                for (var i = 0; i < script.Spec.FrameCount; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await SeekAsync(page, i / (double)script.Spec.Fps);
                    frames.Add(await ScreenshotAsync(page));
                }

                logger.LogInformation(
                    "Отрендерено {FrameCount} кадров {Width}x{Height}",
                    frames.Count, script.Spec.Width, script.Spec.Height);
                return frames;
            }
            finally
            {
                await ClosePageAsync(page);
            }
        }
        finally
        {
            _renderGate.Release();
        }
    }

    public async Task<byte[]> RenderFrameAsync(VideoScript script, double timeSeconds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(script);

        await _renderGate.WaitAsync(cancellationToken);
        try
        {
            var browser = await browserHost.GetBrowserAsync(cancellationToken);
            var page = await CreatePageAsync(browser, script);
            try
            {
                await SeekAsync(page, timeSeconds);
                return await ScreenshotAsync(page);
            }
            finally
            {
                await ClosePageAsync(page);
            }
        }
        finally
        {
            _renderGate.Release();
        }
    }

    public async Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var browser = await browserHost.GetBrowserAsync(cancellationToken);
            return new ComponentHealth(true, $"Chromium (Playwright) готов: версия {browser.Version}.");
        }
        catch (Exception ex)
        {
            return new ComponentHealth(false, $"Chromium недоступен: {ex.Message}");
        }
    }

    private async Task<IPage> CreatePageAsync(IBrowser browser, VideoScript script)
    {
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            ViewportSize = new ViewportSize { Width = script.Spec.Width, Height = script.Spec.Height },
        });
        page.SetDefaultTimeout(_options.NavigationTimeoutMs);
        await page.SetContentAsync(htmlBuilder.Build(script), new PageSetContentOptions
        {
            WaitUntil = WaitUntilState.Load,
        });
        return page;
    }

    private static async Task SeekAsync(IPage page, double timeSeconds)
    {
        // "window.__seek" вычисляется в функцию — Playwright вызывает её с аргументом t.
        await page.EvaluateAsync("window.__seek", timeSeconds);
    }

    private Task<byte[]> ScreenshotAsync(IPage page) =>
        page.ScreenshotAsync(new PageScreenshotOptions
        {
            Type = ScreenshotType.Png,
            Timeout = _options.ScreenshotTimeoutMs,
        });

    private static async Task ClosePageAsync(IPage page)
    {
        try
        {
            await page.CloseAsync();
        }
        catch (Exception)
        {
            // Страница уже закрыта вместе с браузером.
        }
    }
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// Детерминированный рендер HTML-шаблона (после подстановки данных):
/// страница ставится в момент времени t через window.__seek(t) шаблона,
/// либо generic-драйвером — пауза всех CSS-анимаций + currentTime = t·1000
/// (Web Animations API). Кадр зависит только от t, как у timecut.
/// </summary>
public sealed class TemplatePlaywrightRenderer(
    PlaywrightBrowserHost browserHost,
    IOptions<RenderingOptions> options,
    ILogger<TemplatePlaywrightRenderer> logger) : ITemplateRenderer
{
    private readonly RenderingOptions _options = options.Value;

    private readonly SemaphoreSlim _renderGate = new(1, 1);

    /// <summary>
    /// Драйвер seek: если шаблон определил window.__seek(t) — вызываем его;
    /// иначе останавливаем все анимации страницы в момент t (секунды).
    /// Playwright вызывает функцию с аргументом t.
    /// </summary>
    private const string SeekExpression = """
        (t) => {
          if (typeof window.__seek === 'function') { window.__seek(t); return; }
          var ms = Math.max(0, t * 1000);
          document.getAnimations().forEach(function (animation) {
            animation.pause();
            animation.currentTime = ms;
          });
        }
        """;

    public async Task<IReadOnlyList<byte[]>> RenderFramesAsync(string html, RenderSpec spec, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(html);
        ArgumentNullException.ThrowIfNull(spec);

        var frames = new List<byte[]>(spec.FrameCount);

        await _renderGate.WaitAsync(cancellationToken);
        try
        {
            var browser = await browserHost.GetBrowserAsync(cancellationToken);
            var page = await CreatePageAsync(browser, html, spec);
            try
            {
                for (var i = 0; i < spec.FrameCount; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await page.EvaluateAsync(SeekExpression, i / (double)spec.Fps);
                    frames.Add(await ScreenshotAsync(page));
                }

                logger.LogInformation(
                    "Шаблон отрендерен: {FrameCount} кадров {Width}x{Height}",
                    frames.Count, spec.Width, spec.Height);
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

    public async Task<byte[]> RenderFrameAsync(string html, RenderSpec spec, double timeSeconds, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(html);
        ArgumentNullException.ThrowIfNull(spec);

        await _renderGate.WaitAsync(cancellationToken);
        try
        {
            var browser = await browserHost.GetBrowserAsync(cancellationToken);
            var page = await CreatePageAsync(browser, html, spec);
            try
            {
                await page.EvaluateAsync(SeekExpression, timeSeconds);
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

    private async Task<IPage> CreatePageAsync(IBrowser browser, string html, RenderSpec spec)
    {
        var page = await browser.NewPageAsync(new BrowserNewPageOptions
        {
            ViewportSize = new ViewportSize { Width = spec.Width, Height = spec.Height },
        });
        page.SetDefaultTimeout(_options.NavigationTimeoutMs);
        // NetworkIdle — ждём встроенные ресурсы (data:-URL не тормозят; страховка от внешних ссылок).
        await page.SetContentAsync(html, new PageSetContentOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle,
        });
        return page;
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

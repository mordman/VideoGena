using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// Единственный экземпляр headless Chromium на процесс (ленивая инициализация,
/// double-checked locking). Используется рендерерами CSS-сцен и HTML-шаблонов.
/// </summary>
public sealed class PlaywrightBrowserHost(
    IOptions<RenderingOptions> options,
    ILogger<PlaywrightBrowserHost> logger) : IAsyncDisposable
{
    private readonly RenderingOptions _options = options.Value;
    private readonly SemaphoreSlim _browserLock = new(1, 1);

    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task<IBrowser> GetBrowserAsync(CancellationToken cancellationToken = default)
    {
        if (_browser is not null)
        {
            return _browser;
        }

        await _browserLock.WaitAsync(cancellationToken);
        try
        {
            if (_browser is not null)
            {
                return _browser;
            }

            var launchOptions = new BrowserTypeLaunchOptions { Headless = true };
            if (!string.IsNullOrWhiteSpace(_options.ChromiumExecutablePath))
            {
                // Системный Chromium (например, в Docker-контейнере) требует no-sandbox.
                launchOptions.ExecutablePath = _options.ChromiumExecutablePath;
                launchOptions.Args = [.. _options.LaunchArgs, "--no-sandbox", "--disable-dev-shm-usage", "--disable-gpu"];
                logger.LogInformation("Запуск Chromium из {Path}", _options.ChromiumExecutablePath);
            }
            else if (_options.LaunchArgs.Count > 0)
            {
                launchOptions.Args = [.. _options.LaunchArgs];
                logger.LogInformation("Запуск Chromium Playwright с аргументами {Args}", string.Join(" ", _options.LaunchArgs));
            }
            else
            {
                logger.LogInformation("Запуск Chromium Playwright (браузеры PLAYWRIGHT_BROWSERS_PATH)");
            }

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(launchOptions);
            return _browser;
        }
        finally
        {
            _browserLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _browserLock.WaitAsync();
        try
        {
            if (_browser is not null)
            {
                try
                {
                    await _browser.CloseAsync();
                }
                catch (Exception)
                {
                    // Браузер уже закрыт.
                }

                _browser = null;
            }

            _playwright?.Dispose();
            _playwright = null;
        }
        finally
        {
            _browserLock.Release();
        }
    }
}

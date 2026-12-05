using CssVideoApi.Infrastructure.Options;
using CssVideoApi.Infrastructure.Rendering;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Общий headless Chromium для всех браузерных интеграционных тестов
/// (xUnit collection fixture). Один экземпляр на весь набор — меньше
/// запусков браузера, стабильнее на машинах с низким лимитом потоков.
/// </summary>
public sealed class ChromiumFixture : IAsyncDisposable
{
    public ChromiumFixture()
    {
        Host = new PlaywrightBrowserHost(
            Microsoft.Extensions.Options.Options.Create(new RenderingOptions()),
            NullLogger<PlaywrightBrowserHost>.Instance);
    }

    public PlaywrightBrowserHost Host { get; }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        GC.SuppressFinalize(this);
    }
}

[CollectionDefinition("chromium")]
public sealed class ChromiumCollection : ICollectionFixture<ChromiumFixture>;

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Options;
using CssVideoApi.Infrastructure.Encoding;
using CssVideoApi.Infrastructure.Options;
using CssVideoApi.Infrastructure.Persistence;
using CssVideoApi.Infrastructure.Queues;
using CssVideoApi.Infrastructure.Rendering;
using CssVideoApi.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CssVideoApi.Infrastructure;

public static class DependencyInjection
{
    /// <summary>Регистрация инфраструктуры: рендер, кодирование, хранилище, очередь, воркер.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RenderOptions>().Bind(configuration.GetSection("Render"));
        services.AddOptions<RenderingOptions>().Bind(configuration.GetSection("Rendering"));
        services.AddOptions<EncodingOptions>().Bind(configuration.GetSection("Encoding"));
        services.AddOptions<StorageOptions>().Bind(configuration.GetSection("Storage"));

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IScenarioRepository, InMemoryScenarioRepository>();
        services.AddSingleton<IRenderJobRepository, InMemoryRenderJobRepository>();
        services.AddSingleton<IRenderPayloadStore, RenderPayloadStore>();
        services.AddSingleton<IVideoStorage, LocalVideoStorage>();

        // Один headless Chromium на процесс — общий для CSS-сцен и HTML-шаблонов.
        services.AddSingleton<PlaywrightBrowserHost>();
        services.AddSingleton<StageHtmlBuilder>();
        services.AddSingleton<ITemplateComposer, TemplateComposer>();

        services.AddSingleton<IVideoEncoder, FfmpegVideoEncoder>();
        services.AddSingleton<IAudioProbe, FfprobeAudioProbe>();
        services.AddSingleton<IFrameRenderer, PlaywrightFrameRenderer>();
        services.AddSingleton<ITemplateRenderer, TemplatePlaywrightRenderer>();
        services.AddSingleton<IRenderQueue, ChannelRenderQueue>();
        services.AddHostedService<RenderWorker>();

        return services;
    }
}

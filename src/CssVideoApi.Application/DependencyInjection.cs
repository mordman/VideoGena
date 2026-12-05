using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace CssVideoApi.Application;

public static class DependencyInjection
{
    /// <summary>Регистрация сервисов прикладного слоя.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<VideoScriptValidator>();
        services.AddSingleton<AppRuntimeInfo>();
        services.AddSingleton<ScriptResolver>();
        services.AddSingleton<AnimationService>();
        services.AddSingleton<ScenarioService>();
        services.AddSingleton<RenderService>();
        services.AddSingleton<PreviewService>();
        services.AddSingleton<StatsService>();
        services.AddSingleton<HealthService>();
        services.AddSingleton<TemplatePreparer>();
        services.AddSingleton<TemplateRenderService>();
        services.AddSingleton<TemplatePreviewService>();
        services.AddSingleton<RenderPipelineExecutor>();
        return services;
    }
}

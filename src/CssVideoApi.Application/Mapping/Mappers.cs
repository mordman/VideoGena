using CssVideoApi.Application.Dtos;
using CssVideoApi.Domain;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Mapping;

/// <summary>
/// Ручные (без reflection) мапперы домен → DTO и DTO → домен.
/// </summary>
public static class Mappers
{
    // ---- Domain → DTO ----

    public static RenderJobDto ToDto(this RenderJob job) => new()
    {
        Id = job.Id,
        Name = job.Name,
        Status = job.Status.ToString(),
        Source = job.Source.ToString(),
        ScenarioId = job.ScenarioId,
        Format = job.Format.ToString().ToLowerInvariant(),
        Spec = new RenderSpecDto
        {
            Width = job.Spec.Width,
            Height = job.Spec.Height,
            Fps = job.Spec.Fps,
            Duration = job.Spec.DurationSeconds,
        },
        FrameCount = job.FrameCount,
        Output = job.Status == RenderStatus.Succeeded && job.OutputFileName is not null
            ? new JobOutputDto
            {
                FileName = job.OutputFileName,
                SizeBytes = job.OutputSizeBytes ?? 0,
                ContentType = job.Format.ContentType(),
                DownloadUrl = $"/api/videos/{job.Id}/content",
            }
            : null,
        Error = job.Error,
        CreatedAtUtc = job.CreatedAtUtc,
        StartedAtUtc = job.StartedAtUtc,
        CompletedAtUtc = job.CompletedAtUtc,
        RenderTimeMs = job.RenderTimeMs,
    };

    public static ScenarioDto ToDto(this Scenario scenario) => new()
    {
        Id = scenario.Id,
        Name = scenario.Name,
        Description = scenario.Description,
        Script = scenario.Script.ToDto(),
        CreatedAtUtc = scenario.CreatedAtUtc,
        UpdatedAtUtc = scenario.UpdatedAtUtc,
    };

    public static VideoScriptDto ToDto(this VideoScript script) => new()
    {
        Width = script.Spec.Width,
        Height = script.Spec.Height,
        Fps = script.Spec.Fps,
        Duration = script.Spec.DurationSeconds,
        Background = script.Background,
        Scenes = script.Scenes.Select(s => s.ToDto()).ToList(),
    };

    public static SceneDto ToDto(this Scene scene) => new()
    {
        Text = scene.Text,
        Start = scene.Start,
        End = scene.End,
        Animation = scene.Animation,
        Color = scene.Color,
        FontSize = scene.FontSize,
        Background = scene.Background,
    };

    public static AnimationDto ToDto(this AnimationDefinition animation) => new()
    {
        Name = animation.Name,
        Description = animation.Description,
        DurationMs = animation.DurationMs,
    };
}

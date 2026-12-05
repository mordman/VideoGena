using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.Exceptions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain;

/// <summary>
/// Полный сценарий видео (аналог data.json из руководства):
/// спецификация + фон + список сцен. Носитель только корректных данных —
/// некорректные Create отклоняет.
/// </summary>
public sealed class VideoScript
{
    private VideoScript(RenderSpec spec, string background, IReadOnlyList<Scene> scenes)
    {
        Spec = spec;
        Background = background;
        Scenes = scenes;
    }

    public RenderSpec Spec { get; }

    /// <summary>Фон видео (#RGB / #RRGGBB).</summary>
    public string Background { get; }

    public IReadOnlyList<Scene> Scenes { get; }

    public static VideoScript Create(RenderSpec spec, string? background, IReadOnlyList<Scene> scenes)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(scenes);

        var errors = Validate(spec, background, scenes);
        if (errors.Count > 0)
        {
            throw new DomainException(string.Join(" ", errors));
        }

        return new VideoScript(spec, background ?? VideoLimits.DefaultBackground, scenes);
    }

    /// <summary>Возвращает список ошибок; пустой список — сценарий корректен.</summary>
    public static IReadOnlyList<string> Validate(RenderSpec spec, string? background, IReadOnlyList<Scene> scenes)
    {
        var errors = new List<string>();

        if (background is not null && !Guard.IsValidHexColor(background))
        {
            errors.Add($"background '{background}' не является hex-цветом (#RGB или #RRGGBB).");
        }

        if (scenes.Count == 0)
        {
            errors.Add("scenes не может быть пустым — нужно хотя бы одна сцена.");
        }
        else if (scenes.Count > VideoLimits.MaxScenes)
        {
            errors.Add($"scenes содержит {scenes.Count} сцен, максимум {VideoLimits.MaxScenes}.");
        }
        else
        {
            // Правила относительно длительности и наложения проверяем по отсортированному таймлайну.
            var timeline = scenes.OrderBy(s => s.Start).ToList();
            for (var i = 0; i < timeline.Count; i++)
            {
                var scene = timeline[i];
                if (scene.End > spec.DurationSeconds)
                {
                    errors.Add($"сцена {i} ('{scene.Text}') выходит за пределы duration: end={scene.End:0.###} > {spec.DurationSeconds:0.###}.");
                }

                if (i > 0)
                {
                    var previous = timeline[i - 1];
                    if (scene.Start < previous.End)
                    {
                        errors.Add(
                            $"сцены '{previous.Text}' и '{scene.Text}' перекрываются по времени " +
                            $"({previous.Start:0.###}–{previous.End:0.###} и {scene.Start:0.###}–{scene.End:0.###}).");
                    }
                }
            }
        }

        return errors;
    }
}

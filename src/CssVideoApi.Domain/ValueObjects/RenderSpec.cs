using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Exceptions;

namespace CssVideoApi.Domain.ValueObjects;

/// <summary>
/// Параметры видео-спецификации: разрешение, частота кадров, длительность.
/// Инварианты проверяются в <see cref="Validate"/> — единый источник правил
/// для Application-валидатора и фабрики.
/// </summary>
public sealed record RenderSpec
{
    private RenderSpec(int width, int height, int fps, double durationSeconds)
    {
        Width = width;
        Height = height;
        Fps = fps;
        DurationSeconds = durationSeconds;
    }

    public int Width { get; }

    public int Height { get; }

    public int Fps { get; }

    public double DurationSeconds { get; }

    /// <summary>Количество кадров: ceil(duration × fps).</summary>
    public int FrameCount => (int)Math.Ceiling(DurationSeconds * Fps);

    /// <summary>Шаг таймлайна между кадрами, секунды.</summary>
    public double FrameStepSeconds => 1.0 / Fps;

    public static RenderSpec Create(int width, int height, int fps, double durationSeconds)
    {
        var errors = Validate(width, height, fps, durationSeconds);
        if (errors.Count > 0)
        {
            throw new DomainException(string.Join(" ", errors));
        }

        return new RenderSpec(width, height, fps, durationSeconds);
    }

    /// <summary>Возвращает список ошибок; пустой список — спецификация корректна.</summary>
    public static IReadOnlyList<string> Validate(int width, int height, int fps, double durationSeconds)
    {
        var errors = new List<string>();

        if (width is < VideoLimits.MinWidth or > VideoLimits.MaxWidth)
        {
            errors.Add($"width должен быть в диапазоне {VideoLimits.MinWidth}–{VideoLimits.MaxWidth} (получено {width}).");
        }
        else if (width % 2 != 0)
        {
            errors.Add($"width должен быть чётным для кодеков yuv420p (получено {width}).");
        }

        if (height is < VideoLimits.MinHeight or > VideoLimits.MaxHeight)
        {
            errors.Add($"height должен быть в диапазоне {VideoLimits.MinHeight}–{VideoLimits.MaxHeight} (получено {height}).");
        }
        else if (height % 2 != 0)
        {
            errors.Add($"height должен быть чётным для кодеков yuv420p (получено {height}).");
        }

        if (fps is < VideoLimits.MinFps or > VideoLimits.MaxFps)
        {
            errors.Add($"fps должен быть в диапазоне {VideoLimits.MinFps}–{VideoLimits.MaxFps} (получено {fps}).");
        }

        if (durationSeconds < VideoLimits.MinDurationSeconds || durationSeconds > VideoLimits.MaxDurationSeconds)
        {
            errors.Add(
                $"duration должна быть в диапазоне {VideoLimits.MinDurationSeconds:0.#}–{VideoLimits.MaxDurationSeconds:0.#} секунд " +
                $"(получено {durationSeconds:0.###}).");
        }

        if (double.IsFinite(durationSeconds))
        {
            var frames = (int)Math.Ceiling(durationSeconds * fps);
            if (frames > VideoLimits.MaxFrames)
            {
                errors.Add($"кадров получается {frames}, максимум {VideoLimits.MaxFrames}; уменьшите duration или fps.");
            }
        }

        return errors;
    }
}

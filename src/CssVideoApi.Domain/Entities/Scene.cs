using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Exceptions;

namespace CssVideoApi.Domain.Entities;

/// <summary>
/// Одна сцена таймлайна: текст, окно времени [Start; End), анимация появления,
/// необязательные стили (цвет, размер шрифта, фон сцены).
/// </summary>
public sealed class Scene
{
    private Scene(string text, double start, double end, string animation, string? color, int? fontSize, string? background)
    {
        Text = text;
        Start = start;
        End = end;
        Animation = animation;
        Color = color;
        FontSize = fontSize;
        Background = background;
    }

    public string Text { get; }

    /// <summary>Начало сцены, секунды от начала видео.</summary>
    public double Start { get; }

    /// <summary>Конец сцены (не включается), секунды от начала видео.</summary>
    public double End { get; }

    public string Animation { get; }

    /// <summary>Hex-цвет текста (#RGB / #RRGGBB) или null → белый.</summary>
    public string? Color { get; }

    /// <summary>Размер шрифта, px, или null → 96.</summary>
    public int? FontSize { get; }

    /// <summary>Hex-фон сцены или null → фон видео.</summary>
    public string? Background { get; }

    public double DurationSeconds => End - Start;

    public static Scene Create(
        string text,
        double start,
        double end,
        string animation,
        string? color = null,
        int? fontSize = null,
        string? background = null)
    {
        var errors = Validate(text, start, end, animation, color, fontSize, background);
        if (errors.Count > 0)
        {
            throw new DomainException(string.Join(" ", errors));
        }

        return new Scene(text, start, end, animation, color, fontSize, background);
    }

    /// <summary>Возвращает список ошибок; пустой список — сцена корректна.</summary>
    public static IReadOnlyList<string> Validate(
        string? text,
        double start,
        double end,
        string? animation,
        string? color,
        int? fontSize,
        string? background)
    {
        var errors = new List<string>();

        if (text is null)
        {
            errors.Add("scenes[].text обязателен (может быть пустой строкой).");
        }
        else if (text.Length > VideoLimits.MaxTextLength)
        {
            errors.Add($"scenes[].text длиннее {VideoLimits.MaxTextLength} символов (получено {text.Length}).");
        }

        if (!AnimationCatalog.Contains(animation))
        {
            errors.Add($"scenes[].animation '{animation}' неизвестен; доступные: {string.Join(", ", AnimationCatalog.All.Select(a => a.Name))}.");
        }

        if (double.IsFinite(start) && double.IsFinite(end))
        {
            if (start < 0)
            {
                errors.Add($"scenes[].start не может быть отрицательным (получено {start:0.###}).");
            }

            if (end <= start)
            {
                errors.Add($"scenes[].end должен быть больше start (start={start:0.###}, end={end:0.###}).");
            }
            else if (end - start < VideoLimits.MinSceneSeconds)
            {
                errors.Add($"сцена короче {VideoLimits.MinSceneSeconds:0.##} с (start={start:0.###}, end={end:0.###}).");
            }
        }
        else
        {
            errors.Add("scenes[].start и scenes[].end должны быть числами.");
        }

        if (fontSize is < VideoLimits.MinFontSize or > VideoLimits.MaxFontSize)
        {
            errors.Add($"scenes[].fontSize должен быть в диапазоне {VideoLimits.MinFontSize}–{VideoLimits.MaxFontSize} (получено {fontSize}).");
        }

        if (!Guard.IsValidHexColor(color))
        {
            errors.Add($"scenes[].color '{color}' не является hex-цветом (#RGB или #RRGGBB).");
        }

        if (!Guard.IsValidHexColor(background))
        {
            errors.Add($"scenes[].background '{background}' не является hex-цветом (#RGB или #RRGGBB).");
        }

        return errors;
    }
}

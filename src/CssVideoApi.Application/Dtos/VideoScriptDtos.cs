namespace CssVideoApi.Application.Dtos;

/// <summary>Сцена таймлайна — аналог элемента scenes[] из data.json.</summary>
public sealed class SceneDto
{
    public string? Text { get; set; }

    public double? Start { get; set; }

    public double? End { get; set; }

    public string? Animation { get; set; }

    public string? Color { get; set; }

    public int? FontSize { get; set; }

    public string? Background { get; set; }
}

/// <summary>Спецификация видео — аналог корня data.json.</summary>
public sealed class VideoScriptDto
{
    public int? Width { get; set; }

    public int? Height { get; set; }

    public int? Fps { get; set; }

    public double? Duration { get; set; }

    public string? Background { get; set; }

    public List<SceneDto>? Scenes { get; set; }
}

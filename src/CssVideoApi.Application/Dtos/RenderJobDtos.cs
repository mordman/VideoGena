namespace CssVideoApi.Application.Dtos;

public sealed class RenderSpecDto
{
    public int Width { get; init; }

    public int Height { get; init; }

    public int Fps { get; init; }

    public double Duration { get; init; }
}

public sealed class JobOutputDto
{
    public string FileName { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    public string ContentType { get; init; } = string.Empty;

    public string DownloadUrl { get; init; } = string.Empty;
}

/// <summary>Задача рендеринга — ресурс, который возвращают /api/videos*.</summary>
public sealed class RenderJobDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public string Source { get; init; } = string.Empty;

    public Guid? ScenarioId { get; init; }

    public string Format { get; init; } = string.Empty;

    public RenderSpecDto Spec { get; init; } = new();

    public int? FrameCount { get; init; }

    public JobOutputDto? Output { get; init; }

    public string? Error { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset? StartedAtUtc { get; init; }

    public DateTimeOffset? CompletedAtUtc { get; init; }

    public double? RenderTimeMs { get; init; }
}

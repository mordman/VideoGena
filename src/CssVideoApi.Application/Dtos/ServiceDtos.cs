namespace CssVideoApi.Application.Dtos;

public sealed class AnimationDto
{
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public int DurationMs { get; init; }
}

public sealed class StatsDto
{
    public int TotalJobs { get; init; }

    public IReadOnlyDictionary<string, int> JobsByStatus { get; init; } =
        new Dictionary<string, int>();

    public int ScenariosStored { get; init; }

    public long FramesRendered { get; init; }

    public long BytesProduced { get; init; }

    public int QueueDepth { get; init; }

    public double UptimeSeconds { get; init; }
}

/// <summary>Состояние одного компонента системы.</summary>
public sealed class HealthComponentDto
{
    public string Name { get; init; } = string.Empty;

    public bool Ok { get; init; }

    public string Detail { get; init; } = string.Empty;
}

/// <summary>Ответ /api/health.</summary>
public sealed class HealthReportDto
{
    public string Status { get; init; } = string.Empty;

    public double UptimeSeconds { get; init; }

    public IReadOnlyList<HealthComponentDto> Checks { get; init; } = [];
}

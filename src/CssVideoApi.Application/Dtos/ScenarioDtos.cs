namespace CssVideoApi.Application.Dtos;

public sealed class CreateScenarioRequest
{
    public string? Name { get; set; }

    public string? Description { get; set; }

    public required VideoScriptDto Script { get; set; }
}

public sealed class UpdateScenarioRequest
{
    public string? Name { get; set; }

    public string? Description { get; set; }

    public required VideoScriptDto Script { get; set; }
}

public sealed class ScenarioDto
{
    public Guid Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;

    public VideoScriptDto Script { get; init; } = new();

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }
}

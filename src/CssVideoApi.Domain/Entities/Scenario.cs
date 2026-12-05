using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Exceptions;

namespace CssVideoApi.Domain.Entities;

/// <summary>
/// Сохранённый сценарий (шаблон видео): имя, описание и полный VideoScript.
/// </summary>
public sealed class Scenario
{
    private Scenario(Guid id, string name, string description, VideoScript script, DateTimeOffset createdAtUtc)
    {
        Id = id;
        Name = name;
        Description = description;
        Script = script;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; }

    public string Name { get; private set; }

    public string Description { get; private set; }

    public VideoScript Script { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Scenario Create(string? name, string? description, VideoScript script, DateTimeOffset createdAtUtc)
    {
        ValidateName(name);
        return new Scenario(
            Guid.NewGuid(),
            name!.Trim(),
            TruncateDescription(description),
            script ?? throw new ArgumentNullException(nameof(script)),
            createdAtUtc);
    }

    public void Update(string? name, string? description, VideoScript script, DateTimeOffset updatedAtUtc)
    {
        ValidateName(name);
        Name = name!.Trim();
        Description = TruncateDescription(description);
        Script = script ?? throw new ArgumentNullException(nameof(script));
        UpdatedAtUtc = updatedAtUtc;
    }

    private static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException("name сценария обязателен.");
        }

        if (name.Trim().Length > VideoLimits.ScenarioNameMaxLength)
        {
            throw new DomainException($"name сценария длиннее {VideoLimits.ScenarioNameMaxLength} символов (получено {name.Trim().Length}).");
        }
    }

    private static string TruncateDescription(string? description) =>
        string.IsNullOrWhiteSpace(description)
            ? string.Empty
            : (description.Trim().Length <= VideoLimits.ScenarioDescriptionMaxLength
                ? description.Trim()
                : throw new DomainException(
                    $"description сценария длиннее {VideoLimits.ScenarioDescriptionMaxLength} символов."));
}

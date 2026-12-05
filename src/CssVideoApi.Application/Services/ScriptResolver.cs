using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Mapping;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Разрешение сценария для рендера: inline-сценарий из запроса или сохранённый по id.
/// Общая логика для /api/videos и /api/preview.
/// </summary>
public sealed class ScriptResolver(
    IScenarioRepository scenarios,
    VideoScriptValidator validator)
{
    public sealed record ResolvedScript(VideoScript Script, Guid? ScenarioId);

    public async Task<ResolvedScript> ResolveAsync(Guid? scenarioId, VideoScriptDto? scriptDto, CancellationToken cancellationToken = default)
    {
        if (scenarioId is { } id)
        {
            if (scriptDto is not null)
            {
                throw new ValidationException(["Передавайте либо script, либо scenarioId — не оба одновременно."]);
            }

            var scenario = await scenarios.GetAsync(id, cancellationToken)
                ?? throw new NotFoundException($"Сценарий {id} не найден.");

            return new ResolvedScript(scenario.Script, scenario.Id);
        }

        if (scriptDto is null)
        {
            throw new ValidationException(["Нужен script (inline-сценарий) или scenarioId (id сохранённого сценария)."]);
        }

        var result = validator.Validate(scriptDto);
        if (!result.IsValid)
        {
            throw new ValidationException([.. result.Errors]);
        }

        return new ResolvedScript(result.Script!, null);
    }
}

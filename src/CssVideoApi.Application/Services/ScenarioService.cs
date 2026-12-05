using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Mapping;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain;
using CssVideoApi.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CssVideoApi.Application.Services;

/// <summary>
/// CRUD библиотеки сценариев: /api/scenarios.
/// </summary>
public sealed class ScenarioService(
    IScenarioRepository scenarios,
    VideoScriptValidator validator,
    IClock clock,
    ILogger<ScenarioService> logger)
{
    public async Task<ScenarioDto> CreateAsync(CreateScenarioRequest request, CancellationToken cancellationToken = default)
    {
        var script = ValidateScript(request.Script);
        var scenario = Scenario.Create(request.Name, request.Description, script, clock.UtcNow);

        if (await scenarios.GetByNameAsync(scenario.Name, cancellationToken) is not null)
        {
            throw new ConflictException($"Сценарий с именем '{scenario.Name}' уже существует.");
        }

        var created = await scenarios.AddAsync(scenario, cancellationToken);
        logger.LogInformation("Создан сценарий {ScenarioId} '{Name}'", created.Id, created.Name);
        return created.ToDto();
    }

    public async Task<ScenarioDto> UpdateAsync(Guid id, UpdateScenarioRequest request, CancellationToken cancellationToken = default)
    {
        var existing = await scenarios.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Сценарий {id} не найден.");

        var script = ValidateScript(request.Script);

        var newName = request.Name ?? existing.Name;
        if (!string.Equals(newName, existing.Name, StringComparison.Ordinal))
        {
            var duplicate = await scenarios.GetByNameAsync(newName, cancellationToken);
            if (duplicate is not null && duplicate.Id != existing.Id)
            {
                throw new ConflictException($"Сценарий с именем '{newName}' уже существует.");
            }
        }

        existing.Update(request.Name ?? existing.Name, request.Description, script, clock.UtcNow);
        var updated = await scenarios.UpdateAsync(existing, cancellationToken);
        logger.LogInformation("Обновлён сценарий {ScenarioId}", id);
        return updated.ToDto();
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _ = await scenarios.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Сценарий {id} не найден.");

        await scenarios.DeleteAsync(id, cancellationToken);
        logger.LogInformation("Удалён сценарий {ScenarioId}", id);
    }

    public async Task<ScenarioDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var scenario = await scenarios.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Сценарий {id} не найден.");

        return scenario.ToDto();
    }

    public async Task<IReadOnlyList<ScenarioDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var list = await scenarios.ListAsync(cancellationToken);
        return list.Select(s => s.ToDto()).ToList();
    }

    /// <summary>
    /// Добавляет демо-сценарий из руководства ("Привет / Как дела / Покой"),
    /// если библиотека пуста. Вызывается на старте приложения.
    /// </summary>
    public async Task SeedDemoScenarioAsync(CancellationToken cancellationToken = default)
    {
        const string demoName = "Демо: Привет → Как дела → Пока";
        if (await scenarios.GetByNameAsync(demoName, cancellationToken) is not null)
        {
            return;
        }

        var script = DemoScripts.HelloGuide();
        var scenario = Scenario.Create(demoName, "Демо-сценарий из руководства «Как сделать видео из CSS-анимации».", script, clock.UtcNow);
        await scenarios.AddAsync(scenario, cancellationToken);
        logger.LogInformation("Добавлен демо-сценарий {ScenarioId}", scenario.Id);
    }

    private VideoScript ValidateScript(VideoScriptDto scriptDto)
    {
        var result = validator.Validate(scriptDto);
        if (!result.IsValid)
        {
            throw new ValidationException([.. result.Errors]);
        }

        return result.Script!;
    }
}

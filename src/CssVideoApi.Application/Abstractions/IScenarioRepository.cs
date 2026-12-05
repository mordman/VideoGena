using CssVideoApi.Domain.Entities;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Репозиторий сохранённых сценариев. Инвариант уникальности имени — на реализации.
/// </summary>
public interface IScenarioRepository
{
    Task<Scenario> AddAsync(Scenario scenario, CancellationToken cancellationToken = default);

    Task<Scenario> UpdateAsync(Scenario scenario, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Scenario?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Scenario?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Scenario>> ListAsync(CancellationToken cancellationToken = default);
}

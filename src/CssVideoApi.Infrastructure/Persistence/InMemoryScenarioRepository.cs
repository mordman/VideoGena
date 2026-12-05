using System.Collections.Concurrent;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Domain.Entities;

namespace CssVideoApi.Infrastructure.Persistence;

/// <summary>
/// Потокобезопасное хранилище сценариев в памяти. Уникальность имени — инвариант репозитория.
/// В продакшене заменяется EF Core / Dapper-реализацией IScenarioRepository без изменения остальных слоёв.
/// </summary>
public sealed class InMemoryScenarioRepository : IScenarioRepository
{
    private readonly ConcurrentDictionary<Guid, Scenario> _scenarios = new();
    private readonly object _nameLock = new();

    public Task<Scenario> AddAsync(Scenario scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        lock (_nameLock)
        {
            if (FindByName(scenario.Name) is not null)
            {
                throw new ConflictException($"Сценарий с именем '{scenario.Name}' уже существует.");
            }

            _scenarios[scenario.Id] = scenario;
        }

        return Task.FromResult(scenario);
    }

    public Task<Scenario> UpdateAsync(Scenario scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        if (!_scenarios.ContainsKey(scenario.Id))
        {
            throw new NotFoundException($"Сценарий {scenario.Id} не найден.");
        }

        _scenarios[scenario.Id] = scenario;
        return Task.FromResult(scenario);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _scenarios.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    public Task<Scenario?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _scenarios.TryGetValue(id, out var scenario);
        return Task.FromResult(scenario);
    }

    public Task<Scenario?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(FindByName(name));
    }

    public Task<IReadOnlyList<Scenario>> ListAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Scenario> list = _scenarios.Values
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
        return Task.FromResult(list);
    }

    private Scenario? FindByName(string name) =>
        _scenarios.Values.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.Ordinal));
}

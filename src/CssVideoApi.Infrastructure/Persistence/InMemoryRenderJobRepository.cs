using System.Collections.Concurrent;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Infrastructure.Persistence;

/// <summary>
/// Потокобезопасное хранилище задач рендеринга в памяти.
/// </summary>
public sealed class InMemoryRenderJobRepository : IRenderJobRepository
{
    private readonly ConcurrentDictionary<Guid, RenderJob> _jobs = new();

    public Task AddAsync(RenderJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        _ = _jobs.TryAdd(job.Id, job);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(RenderJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        _jobs[job.Id] = job;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _jobs.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    public Task<RenderJob?> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        _jobs.TryGetValue(id, out var job);
        return Task.FromResult(job);
    }

    public Task<IReadOnlyList<RenderJob>> ListAsync(RenderStatus? status = null, CancellationToken cancellationToken = default)
    {
        IEnumerable<RenderJob> query = _jobs.Values;
        if (status is not null)
        {
            query = query.Where(j => j.Status == status);
        }

        IReadOnlyList<RenderJob> list = query
            .OrderByDescending(j => j.CreatedAtUtc)
            .ThenByDescending(j => j.Id)
            .ToList();
        return Task.FromResult(list);
    }
}

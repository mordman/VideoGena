using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Репозиторий задач рендеринга.
/// </summary>
public interface IRenderJobRepository
{
    Task AddAsync(RenderJob job, CancellationToken cancellationToken = default);

    Task UpdateAsync(RenderJob job, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RenderJob?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Список задач, свежие первыми.</summary>
    Task<IReadOnlyList<RenderJob>> ListAsync(RenderStatus? status = null, CancellationToken cancellationToken = default);
}

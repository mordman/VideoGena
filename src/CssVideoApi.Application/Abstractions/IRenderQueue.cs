using CssVideoApi.Domain.Entities;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Очередь задач рендеринга. Гибридная модель API построена поверх неё:
/// PUT в очередь — асинхронный рендер (202), WaitForCompletionAsync — режим ?wait=true.
/// </summary>
public interface IRenderQueue
{
    /// <summary>Постановка в очередь. Кидает <see cref="QueueFullException"/> при переполнении.</summary>
    Task EnqueueAsync(RenderJob job, CancellationToken cancellationToken = default);

    /// <summary>Бесконечный поток задач для фонового воркера.</summary>
    IAsyncEnumerable<RenderJob> DequeueAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Ждёт терминального статуса задачи до <paramref name="timeout"/>.
    /// По таймауту возвращает последнее состояние (возможно, не терминальное).
    /// </summary>
    Task<RenderJob> WaitForCompletionAsync(Guid jobId, TimeSpan timeout, CancellationToken cancellationToken = default);

    /// <summary>Вызывается конвейером рендеринга при переходе задачи в терминальный статус.</summary>
    void NotifyCompleted(RenderJob job);

    /// <summary>Сколько задач ждёт воркера.</summary>
    int PendingCount { get; }
}

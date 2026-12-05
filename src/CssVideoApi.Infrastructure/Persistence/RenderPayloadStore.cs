using System.Collections.Concurrent;
using CssVideoApi.Application.Abstractions;

namespace CssVideoApi.Infrastructure.Persistence;

/// <summary>
/// In-memory хранилище полезных нагрузок задач-шаблонов (HTML + звук).
/// Очищается конвейером рендеринга при терминальном статусе задачи.
/// </summary>
public sealed class RenderPayloadStore : IRenderPayloadStore
{
    private readonly ConcurrentDictionary<Guid, TemplatePayload> _payloads = new();

    public void Set(Guid jobId, TemplatePayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        _payloads[jobId] = payload;
    }

    public TemplatePayload? Get(Guid jobId) =>
        _payloads.TryGetValue(jobId, out var payload) ? payload : null;

    public bool Delete(Guid jobId) => _payloads.TryRemove(jobId, out _);
}

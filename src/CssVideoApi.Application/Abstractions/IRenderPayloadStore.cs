namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Полезная нагрузка задачи-шаблона: финальный HTML (данные уже подставлены)
/// и опциональный звук. Хранится отдельно от доменной сущности RenderJob —
/// медиа-байты не предметная область.
/// </summary>
public sealed record TemplatePayload(string Html, AudioTrack? Audio);

/// <summary>
/// Хранилище полезных нагрузок задач-шаблонов (in-memory).
/// Очищается после терминального статуса задачи.
/// </summary>
public interface IRenderPayloadStore
{
    void Set(Guid jobId, TemplatePayload payload);

    TemplatePayload? Get(Guid jobId);

    /// <summary>Удаляет payload; true — существовал и удалён.</summary>
    bool Delete(Guid jobId);
}

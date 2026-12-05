namespace CssVideoApi.Application.Options;

/// <summary>
/// Настройки процесса рендеринга (секция "Render" в appsettings.json).
/// </summary>
public sealed class RenderOptions
{
    /// <summary>Таймаут режима ?wait=true, секунды.</summary>
    public int SyncWaitTimeoutSeconds { get; set; } = 120;

    /// <summary>Ёмкость внутренней очереди задач.</summary>
    public int QueueCapacity { get; set; } = 100;

    /// <summary>Количество воркеров рендеринга. Больше 1 — параллельный рендер.</summary>
    public int WorkerCount { get; set; } = 1;
}

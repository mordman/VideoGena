using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Exceptions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain.Entities;

/// <summary>
/// Задача рендеринга: агрегат со строгим конечным автоматом статусов.
/// Управление только через методы Mark* — недопустимые переходы отклоняются.
/// </summary>
public sealed class RenderJob
{
    private const int NameMaxLength = 100;
    private const int ErrorMaxLength = 2000;

    private RenderJob(
        Guid id,
        string name,
        RenderSource source,
        Guid? scenarioId,
        OutputFormat format,
        RenderSpec spec,
        VideoScript? script,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        Name = name;
        Source = source;
        ScenarioId = scenarioId;
        Format = format;
        Spec = spec;
        Script = script;
        Status = RenderStatus.Queued;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; }

    public string Name { get; private set; }

    public RenderSource Source { get; }

    /// <summary>Id сохранённого сценария, если рендер запущен по ссылке.</summary>
    public Guid? ScenarioId { get; }

    public OutputFormat Format { get; }

    public RenderSpec Spec { get; }

    /// <summary>
    /// Снапшот сценария на момент создания задачи — рендер воспроизводим.
    /// Null для задач-шаблонов (Source = Template): их полезная нагрузка —
    /// HTML+данные+звук — живёт в IRenderPayloadStore.
    /// </summary>
    public VideoScript? Script { get; }

    public RenderStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public string? Error { get; private set; }

    public string? OutputFileName { get; private set; }

    public long? OutputSizeBytes { get; private set; }

    public int? FrameCount { get; private set; }

    /// <summary>Полное время обработки: от старта до терминального статуса.</summary>
    public double? RenderTimeMs { get; private set; }

    public bool IsTerminal => Status.IsTerminal();

    public static RenderJob Create(
        string? name,
        RenderSource source,
        Guid? scenarioId,
        OutputFormat format,
        RenderSpec spec,
        VideoScript? script,
        DateTimeOffset createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var normalizedName = string.IsNullOrWhiteSpace(name)
            ? $"video-{createdAtUtc:yyyyMMdd-HHmmss}"
            : name.Trim();

        if (normalizedName.Length > NameMaxLength)
        {
            throw new DomainException($"name длиннее {NameMaxLength} символов (получено {normalizedName.Length}).");
        }

        return new RenderJob(Guid.NewGuid(), normalizedName, source, scenarioId, format, spec, script, createdAtUtc);
    }

    public void MarkRendering(DateTimeOffset at)
    {
        EnsureTransition(RenderStatus.Queued, RenderStatus.Rendering);
        Status = RenderStatus.Rendering;
        StartedAtUtc = at;
    }

    public void MarkEncoding(DateTimeOffset at)
    {
        EnsureTransition(RenderStatus.Rendering, RenderStatus.Encoding);
        Status = RenderStatus.Encoding;
    }

    public void MarkSucceeded(string outputFileName, long outputSizeBytes, int frameCount, DateTimeOffset at)
    {
        EnsureTransition(RenderStatus.Encoding, RenderStatus.Succeeded);
        if (string.IsNullOrWhiteSpace(outputFileName))
        {
            throw new DomainException("Имя выходного файла не может быть пустым.");
        }

        if (outputSizeBytes <= 0)
        {
            throw new DomainException("Размер выходного файла должен быть положительным.");
        }

        Status = RenderStatus.Succeeded;
        OutputFileName = outputFileName;
        OutputSizeBytes = outputSizeBytes;
        FrameCount = frameCount;
        Complete(at);
    }

    public void MarkFailed(string error, DateTimeOffset at)
    {
        if (IsTerminal)
        {
            throw new RenderStateException(Status.ToString(), RenderStatus.Failed.ToString());
        }

        Status = RenderStatus.Failed;
        Error = string.IsNullOrWhiteSpace(error)
            ? "Неизвестная ошибка рендеринга."
            : Truncate(error, ErrorMaxLength);
        Complete(at);
    }

    private void Complete(DateTimeOffset at)
    {
        CompletedAtUtc = at;
        if (StartedAtUtc.HasValue)
        {
            RenderTimeMs = Math.Max(0, (at - StartedAtUtc.Value).TotalMilliseconds);
        }
    }

    private void EnsureTransition(RenderStatus expectedFrom, RenderStatus to)
    {
        if (Status != expectedFrom)
        {
            throw new RenderStateException(Status.ToString(), to.ToString());
        }
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 1)] + "…";
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Mapping;
using CssVideoApi.Application.Options;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Управление задачами рендеринга: /api/videos.
/// Гибридная модель: по умолчанию задача ставится в очередь (HTTP 202),
/// при ?wait=true запрос ждёт готовности до таймаута.
/// </summary>
public sealed class RenderService(
    IRenderJobRepository jobs,
    IVideoStorage storage,
    IRenderPayloadStore payloads,
    ScriptResolver scriptResolver,
    IRenderQueue queue,
    IClock clock,
    IOptions<RenderOptions> options,
    ILogger<RenderService> logger)
{
    private readonly RenderOptions _options = options.Value;

    /// <summary>
    /// Создаёт задачу рендеринга и ставит её в очередь.
    /// wait=true — ждать терминального статуса (до SyncWaitTimeoutSeconds).
    /// </summary>
    public async Task<RenderJobDto> RenderAsync(RenderRequest request, bool wait, CancellationToken cancellationToken = default)
    {
        var resolved = await scriptResolver.ResolveAsync(request.ScenarioId, request.Script, cancellationToken);

        if (!OutputFormatExtensions.TryParse(request.Format, out var format))
        {
            throw new ValidationException([$"format '{request.Format}' не поддерживается; доступные: mp4, webm, gif."]);
        }

        var job = RenderJob.Create(
            request.Name,
            resolved.ScenarioId is null ? RenderSource.Inline : RenderSource.Scenario,
            resolved.ScenarioId,
            format,
            resolved.Script.Spec,
            resolved.Script,
            clock.UtcNow);

        await jobs.AddAsync(job, cancellationToken);

        try
        {
            await queue.EnqueueAsync(job, cancellationToken);
        }
        catch (QueueFullException ex)
        {
            job.MarkFailed($"Задача не принята: {ex.Message}", clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);
            throw;
        }

        logger.LogInformation(
            "Задача {JobId} ({Source}, {Format}) поставлена в очередь",
            job.Id, job.Source, job.Format);

        if (wait)
        {
            var timeout = TimeSpan.FromSeconds(Math.Max(1, _options.SyncWaitTimeoutSeconds));
            job = await queue.WaitForCompletionAsync(job.Id, timeout, cancellationToken);
        }

        return job.ToDto();
    }

    public async Task<RenderJobDto> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await jobs.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Задача рендеринга {id} не найдена.");

        return job.ToDto();
    }

    public async Task<IReadOnlyList<RenderJobDto>> ListAsync(RenderStatus? status = null, CancellationToken cancellationToken = default)
    {
        var list = await jobs.ListAsync(status, cancellationToken);
        return list.Select(j => j.ToDto()).ToList();
    }

    /// <summary>Открывает готовый файл видео. 404 — задачи/файла нет, 409 — ещё не готова или упала.</summary>
    public async Task<(Stream Content, string FileName, string ContentType)> OpenContentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await jobs.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Задача рендеринга {id} не найдена.");

        if (job.Status != RenderStatus.Succeeded || job.OutputFileName is null)
        {
            throw new ConflictException(
                $"Видео ещё не готово: статус задачи — {job.Status}. Повторите запрос после завершения рендеринга.");
        }

        var stream = storage.OpenRead(job.OutputFileName)
            ?? throw new NotFoundException($"Файл '{job.OutputFileName}' не найден в хранилище.");

        return (stream, job.OutputFileName, job.Format.ContentType());
    }

    /// <summary>Удаляет задачу, её файл и полезную нагрузку шаблона (если осталась).</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var job = await jobs.GetAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Задача рендеринга {id} не найдена.");

        if (job.OutputFileName is not null && storage.Delete(job.OutputFileName))
        {
            logger.LogInformation("Файл {FileName} задачи {JobId} удалён", job.OutputFileName, id);
        }

        payloads.Delete(id);
        await jobs.DeleteAsync(id, cancellationToken);
        logger.LogInformation("Задача {JobId} удалена", id);
    }
}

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
/// Рендер видео из HTML+CSS+JS-шаблона: POST /api/template-videos (multipart).
/// Данные подставляются в шаблон, звук (wav/mp3) mux'ится в видео,
/// длительность по умолчанию берётся из звука. Гибридная модель как у /api/videos:
/// 202 + опрос статуса, либо ?wait=true.
/// </summary>
public sealed class TemplateRenderService(
    TemplatePreparer preparer,
    IRenderJobRepository jobs,
    IRenderPayloadStore payloads,
    IRenderQueue queue,
    IClock clock,
    IOptions<RenderOptions> options,
    ILogger<TemplateRenderService> logger)
{
    private readonly RenderOptions _options = options.Value;

    public async Task<RenderJobDto> RenderAsync(TemplateRenderInput input, bool wait, CancellationToken cancellationToken = default)
    {
        var prepared = await preparer.PrepareAsync(input, cancellationToken);

        var job = RenderJob.Create(
            input.Name,
            RenderSource.Template,
            scenarioId: null,
            prepared.Format,
            prepared.Spec,
            script: null,
            clock.UtcNow);

        payloads.Set(job.Id, new TemplatePayload(prepared.Html, prepared.Audio));
        await jobs.AddAsync(job, cancellationToken);

        try
        {
            await queue.EnqueueAsync(job, cancellationToken);
        }
        catch (QueueFullException ex)
        {
            payloads.Delete(job.Id);
            job.MarkFailed($"Задача не принята: {ex.Message}", clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);
            throw;
        }

        logger.LogInformation(
            "Задача-шаблон {JobId} ({Format}, {Duration:0.###} с, звук: {HasAudio}) поставлена в очередь",
            job.Id, prepared.Format, prepared.Spec.DurationSeconds, prepared.Audio is not null);

        if (wait)
        {
            var timeout = TimeSpan.FromSeconds(Math.Max(1, _options.SyncWaitTimeoutSeconds));
            job = await queue.WaitForCompletionAsync(job.Id, timeout, cancellationToken);
        }

        return job.ToDto();
    }
}

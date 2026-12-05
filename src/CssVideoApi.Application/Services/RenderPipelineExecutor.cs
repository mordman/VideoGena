using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Конвейер рендеринга одной задачи: кадры (CSS-сцена или HTML-шаблон → PNG) →
/// видео (ffmpeg, с опциональным звуком) → хранилище.
/// Оркестрирует абстракции Application; реализации рендера и кодирования — в Infrastructure.
/// Любая ошибка переводит задачу в Failed; терминальный статус сигнализируется очереди,
/// а полезная нагрузка задачи-шаблона освобождается.
/// </summary>
public sealed class RenderPipelineExecutor(
    IRenderJobRepository jobs,
    IFrameRenderer renderer,
    ITemplateRenderer templateRenderer,
    IVideoEncoder encoder,
    IVideoStorage storage,
    IRenderQueue queue,
    IRenderPayloadStore payloads,
    IClock clock,
    ILogger<RenderPipelineExecutor> logger)
{
    /// <summary>Выполняет задачу и возвращает её финальное состояние.</summary>
    public async Task<RenderJob> ExecuteAsync(Guid jobId, CancellationToken cancellationToken = default)
    {
        var job = await jobs.GetAsync(jobId, cancellationToken)
            ?? throw new NotFoundException($"Задача рендеринга {jobId} не найдена.");

        try
        {
            job.MarkRendering(clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);

            IReadOnlyList<byte[]> frames;
            AudioTrack? audio;
            if (job.Source == RenderSource.Template)
            {
                var payload = payloads.Get(jobId)
                    ?? throw new NotFoundException($"Полезная нагрузка задачи-шаблона {jobId} не найдена (задача удалена?).");
                audio = payload.Audio;
                frames = await templateRenderer.RenderFramesAsync(payload.Html, job.Spec, cancellationToken);
            }
            else
            {
                audio = null;
                frames = await renderer.RenderFramesAsync(job.Script!, cancellationToken);
            }

            logger.LogInformation("Задача {JobId}: отрендерено {FrameCount} кадров", jobId, frames.Count);

            job.MarkEncoding(clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);

            var stored = await storage.SaveAsync(
                job.Id,
                job.Format.Extension(),
                destination => encoder.EncodeAsync(frames, job.Spec, job.Format, destination, audio, cancellationToken),
                cancellationToken);

            job.MarkSucceeded(stored.FileName, stored.SizeBytes, frames.Count, clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);

            logger.LogInformation(
                "Задача {JobId} завершена: {FileName} ({SizeBytes} байт, {RenderTimeMs:0} мс)",
                jobId, stored.FileName, stored.SizeBytes, job.RenderTimeMs);
            return job;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Остановка приложения — задачу не портим, воркер будет остановлен вместе с хостом.
            logger.LogWarning("Задача {JobId} прервана остановкой приложения", jobId);
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Задача {JobId} завершилась ошибкой", jobId);
            await FailAsync(job, ex.Message, cancellationToken);
            return job;
        }
        finally
        {
            payloads.Delete(jobId);
            queue.NotifyCompleted(job);
        }
    }

    private async Task FailAsync(RenderJob job, string error, CancellationToken cancellationToken)
    {
        try
        {
            job.MarkFailed(error, clock.UtcNow);
            await jobs.UpdateAsync(job, cancellationToken);
        }
        catch (Exception ex)
        {
            // Задача уже терминальная (например, помечена Failed из-за переполнения очереди).
            logger.LogWarning(ex, "Не удалось пометить задачу {JobId} как Failed: {Error}", job.Id, ex.Message);
        }
    }
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Options;
using CssVideoApi.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Queues;

/// <summary>
/// Фоновый воркер: читает очередь задач и прогоняет их через конвейер рендеринга.
/// Конфигурируемая степень параллелизма (Render:WorkerCount, по умолчанию 1 —
/// детерминированная последовательная обработка как у timecut).
/// </summary>
public sealed class RenderWorker(
    IRenderQueue queue,
    RenderPipelineExecutor executor,
    IOptions<RenderOptions> options,
    ILogger<RenderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerCount = Math.Max(1, options.Value.WorkerCount);
        logger.LogInformation("Воркер рендеринга запущен ({WorkerCount} поток(ов))", workerCount);

        if (workerCount == 1)
        {
            await ConsumeAsync(stoppingToken);
            return;
        }

        var consumers = Enumerable.Range(0, workerCount)
            .Select(_ => ConsumeAsync(stoppingToken));
        await Task.WhenAll(consumers);
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.DequeueAllAsync(stoppingToken))
            {
                try
                {
                    await executor.ExecuteAsync(job.Id, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // ExecuteAsync сам переводит задачу в Failed; сюда попадают только
                    // инфраструктурные сбои (например, задача удалена из репозитория).
                    logger.LogError(ex, "Воркер не смог обработать задачу {JobId}", job.Id);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Остановка приложения.
        }
        finally
        {
            logger.LogInformation("Воркер рендеринга остановлен");
        }
    }
}

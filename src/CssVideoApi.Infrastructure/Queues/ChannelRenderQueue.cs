using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Options;
using CssVideoApi.Domain.Entities;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Queues;

/// <summary>
/// Очередь рендеринга на System.Threading.Channels + реестр ожиданий
/// (TaskCompletionSource) для гибридного режима ?wait=true.
/// </summary>
public sealed class ChannelRenderQueue(
    IRenderJobRepository jobs,
    IOptions<RenderOptions> options) : IRenderQueue
{
    private readonly Channel<Domain.Entities.RenderJob> _channel = Channel.CreateBounded<Domain.Entities.RenderJob>(
        new BoundedChannelOptions(Math.Max(1, options.Value.QueueCapacity))
        {
            SingleReader = options.Value.WorkerCount == 1,
            SingleWriter = false,
        });

    private readonly ConcurrentDictionary<Guid, TaskCompletionSource<RenderJob>> _completions = new();

    public int PendingCount => _channel.Reader.Count;

    public Task EnqueueAsync(RenderJob job, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);

        // Отказ сразу, без ожидания: клиент получает 503 и может повторить.
        if (!_channel.Writer.TryWrite(job))
        {
            throw new QueueFullException($"Очередь рендеринга заполнена ({options.Value.QueueCapacity} задач). Повторите запрос позже.");
        }

        return Task.CompletedTask;
    }

    public async IAsyncEnumerable<RenderJob> DequeueAllAsync([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        while (await _channel.Reader.WaitToReadAsync(cancellationToken))
        {
            while (_channel.Reader.TryRead(out var job))
            {
                yield return job;
            }
        }
    }

    public async Task<RenderJob> WaitForCompletionAsync(Guid jobId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var completion = _completions.GetOrAdd(
            jobId,
            _ => new TaskCompletionSource<RenderJob>(TaskCreationOptions.RunContinuationsAsynchronously));

        // Задача могла завершиться до регистрации ожидания.
        var current = await jobs.GetAsync(jobId, cancellationToken)
            ?? throw new NotFoundException($"Задача рендеринга {jobId} не найдена.");
        if (current.IsTerminal)
        {
            _completions.TryRemove(jobId, out _);
            return current;
        }

        var finished = await Task.WhenAny(completion.Task, Task.Delay(timeout, cancellationToken));
        if (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(cancellationToken);
        }

        if (finished == completion.Task)
        {
            _completions.TryRemove(jobId, out _);
            return completion.Task.Result;
        }

        // Таймаут: возвращаем последнее известное состояние (может быть ещё не терминальным).
        return await jobs.GetAsync(jobId, CancellationToken.None)
            ?? current;
    }

    public void NotifyCompleted(RenderJob job)
    {
        ArgumentNullException.ThrowIfNull(job);

        if (_completions.TryRemove(job.Id, out var completion))
        {
            _ = completion.TrySetResult(job);
        }
    }
}

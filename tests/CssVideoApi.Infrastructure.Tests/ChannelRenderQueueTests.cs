using System.Threading.Channels;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Options;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Persistence;
using CssVideoApi.Infrastructure.Queues;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

public class ChannelRenderQueueTests : IAsyncDisposable
{
    private readonly InMemoryRenderJobRepository _jobs = new();
    private readonly ChannelRenderQueue _queue;
    private readonly CancellationTokenSource _cts = new();

    public ChannelRenderQueueTests()
    {
        _queue = new ChannelRenderQueue(
            _jobs,
            Microsoft.Extensions.Options.Options.Create(new RenderOptions { QueueCapacity = 2, WorkerCount = 1 }));
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync();
        _cts.Dispose();
        GC.SuppressFinalize(this);
    }

    private RenderJob NewJob(string name = "задача") => RenderJob.Create(
        name, RenderSource.Inline, null, OutputFormat.Mp4,
        RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), DateTimeOffset.UtcNow);

    [Fact]
    public async Task Enqueue_Dequeue_ReturnsSameJob()
    {
        var job = NewJob();
        await _jobs.AddAsync(job);

        await _queue.EnqueueAsync(job);

        Assert.Equal(1, _queue.PendingCount);
        var consumed = await ConsumeOneAsync();
        Assert.Same(job, consumed);
        Assert.Equal(0, _queue.PendingCount);
    }

    [Fact]
    public async Task Enqueue_FullQueue_ThrowsImmediately()
    {
        await _queue.EnqueueAsync(NewJob("1"));
        await _queue.EnqueueAsync(NewJob("2"));

        await Assert.ThrowsAsync<QueueFullException>(() => _queue.EnqueueAsync(NewJob("3")));
    }

    [Fact]
    public async Task WaitForCompletion_AfterNotifyCompleted_ReturnsTerminalJob()
    {
        var job = NewJob();
        await _jobs.AddAsync(job);
        await _queue.EnqueueAsync(job);

        // Задача завершается независимо (имитация конвейера).
        job.MarkRendering(job.CreatedAtUtc);
        job.MarkFailed("тест", job.CreatedAtUtc);
        _queue.NotifyCompleted(job);

        var result = await _queue.WaitForCompletionAsync(job.Id, TimeSpan.FromSeconds(1));

        Assert.Same(job, result);
        Assert.True(result.IsTerminal);
    }

    [Fact]
    public async Task WaitForCompletion_CompletesAfterRegistration()
    {
        var job = NewJob();
        await _jobs.AddAsync(job);

        var waiter = _queue.WaitForCompletionAsync(job.Id, TimeSpan.FromSeconds(5));
        await Task.Delay(50); // ожидание уже зарегистрировано

        job.MarkRendering(job.CreatedAtUtc);
        job.MarkEncoding(job.CreatedAtUtc);
        job.MarkSucceeded("f.mp4", 10, 10, job.CreatedAtUtc);
        _queue.NotifyCompleted(job);

        var result = await waiter;

        Assert.Equal(RenderStatus.Succeeded, result.Status);
    }

    [Fact]
    public async Task WaitForCompletion_Timeout_ReturnsCurrentState()
    {
        var job = NewJob();
        await _jobs.AddAsync(job);

        var result = await _queue.WaitForCompletionAsync(job.Id, TimeSpan.FromMilliseconds(100));

        Assert.Same(job, result);
        Assert.Equal(RenderStatus.Queued, result.Status); // не терминальный
    }

    [Fact]
    public async Task WaitForCompletion_JobAlreadyTerminal_ReturnsImmediately()
    {
        var job = NewJob();
        await _jobs.AddAsync(job);
        job.MarkRendering(job.CreatedAtUtc);
        job.MarkFailed("упало", job.CreatedAtUtc);

        // NotifyCompleted уже прошёл до регистрации ожидания.
        _queue.NotifyCompleted(job);

        var result = await _queue.WaitForCompletionAsync(job.Id, TimeSpan.FromSeconds(1));

        Assert.Equal(RenderStatus.Failed, result.Status);
    }

    private async Task<RenderJob> ConsumeOneAsync()
    {
        await foreach (var job in _queue.DequeueAllAsync(_cts.Token))
        {
            return job;
        }

        throw new InvalidOperationException("Очередь пуста.");
    }
}

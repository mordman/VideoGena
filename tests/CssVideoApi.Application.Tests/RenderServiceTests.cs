using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Options;
using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace CssVideoApi.Application.Tests;

public class RenderServiceTests
{
    private readonly Mock<IRenderJobRepository> _jobs = new();
    private readonly Mock<IVideoStorage> _storage = new();
    private readonly Mock<IRenderPayloadStore> _payloads = new();
    private readonly Mock<IRenderQueue> _queue = new();
    private readonly Mock<IClock> _clock = new();
    private readonly RenderService _service;

    public RenderServiceTests()
    {
        _clock.SetupGet(c => c.UtcNow).Returns(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        _service = new RenderService(
            _jobs.Object,
            _storage.Object,
            _payloads.Object,
            new ScriptResolver(new Mock<IScenarioRepository>().Object, new VideoScriptValidator()),
            _queue.Object,
            _clock.Object,
            Microsoft.Extensions.Options.Options.Create(new RenderOptions { SyncWaitTimeoutSeconds = 5 }),
            NullLogger<RenderService>.Instance);
    }

    [Fact]
    public async Task RenderAsync_InlineScript_CreatesQueuedJobAndEnqueues()
    {
        RenderJob? added = null;
        _jobs.Setup(r => r.AddAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((job, _) => added = job)
            .Returns(Task.CompletedTask);

        var result = await _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript() }, wait: false);

        Assert.NotNull(added);
        Assert.Equal(RenderStatus.Queued.ToString(), result.Status);
        Assert.Equal("Inline", result.Source);
        Assert.Equal("mp4", result.Format);
        _queue.Verify(q => q.EnqueueAsync(added!, It.IsAny<CancellationToken>()), Times.Once);
        _queue.Verify(q => q.WaitForCompletionAsync(It.IsAny<Guid>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RenderAsync_Wait_CallsWaitForCompletion()
    {
        RenderJob? added = null;
        _jobs.Setup(r => r.AddAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((job, _) => added = job)
            .Returns(Task.CompletedTask);
        _queue
            .Setup(q => q.WaitForCompletionAsync(It.IsAny<Guid>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, TimeSpan _, CancellationToken _) =>
            {
                var job = added!;
                job.MarkRendering(_clock.Object.UtcNow);
                job.MarkEncoding(_clock.Object.UtcNow);
                job.MarkSucceeded("f.mp4", 42, 3, _clock.Object.UtcNow);
                return job;
            });

        var result = await _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript() }, wait: true);

        Assert.Equal("Succeeded", result.Status);
        Assert.NotNull(result.Output);
        Assert.Equal("/api/videos/" + result.Id + "/content", result.Output!.DownloadUrl);
        _queue.Verify(
            q => q.WaitForCompletionAsync(It.IsAny<Guid>(), TimeSpan.FromSeconds(5), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task RenderAsync_UnknownFormat_ThrowsValidation()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript(), Format = "avi" }, wait: false));

        Assert.Contains(ex.Errors, e => e.Contains("avi"));
    }

    [Fact]
    public async Task RenderAsync_QueueFull_MarksJobFailedAndRethrows()
    {
        RenderJob? added = null;
        _jobs.Setup(r => r.AddAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((job, _) => added = job)
            .Returns(Task.CompletedTask);
        _queue
            .Setup(q => q.EnqueueAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new QueueFullException("очередь заполнена"));

        await Assert.ThrowsAsync<QueueFullException>(() =>
            _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript() }, wait: false));

        Assert.Equal(RenderStatus.Failed, added!.Status);
        Assert.Contains("очередь заполнена", added.Error);
        _jobs.Verify(r => r.UpdateAsync(added!, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RenderAsync_GifFormat_PassesThroughToJob()
    {
        RenderJob? added = null;
        _jobs.Setup(r => r.AddAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((job, _) => added = job)
            .Returns(Task.CompletedTask);

        await _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript(), Format = "GIF" }, wait: false);

        Assert.Equal(OutputFormat.Gif, added!.Format);
    }

    [Fact]
    public async Task RenderAsync_DefaultName_Generated()
    {
        RenderJob? added = null;
        _jobs.Setup(r => r.AddAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((job, _) => added = job)
            .Returns(Task.CompletedTask);

        await _service.RenderAsync(new RenderRequest { Script = TestDto.ValidScript() }, wait: false);

        Assert.StartsWith("video-", added!.Name);
    }
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using Moq;

namespace CssVideoApi.Application.Tests;

public class StatsServiceTests
{
    private readonly Mock<IRenderJobRepository> _jobs = new();
    private readonly Mock<IScenarioRepository> _scenarios = new();
    private readonly Mock<IRenderQueue> _queue = new();
    private readonly Mock<IClock> _clock = new();

    [Fact]
    public async Task GetAsync_AggregatesCounters()
    {
        var start = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        _clock.SetupSequence(c => c.UtcNow)
            .Returns(start)                     // AppRuntimeInfo created
            .Returns(start.AddMinutes(2));      // stats запрос

        var jobs = new List<RenderJob>
        {
            SucceededJob(frames: 180, size: 1000),
            SucceededJob(frames: 90, size: 500),
            FailedJob(),
            QueuedJob(),
        };
        _jobs.Setup(r => r.ListAsync(null, It.IsAny<CancellationToken>())).ReturnsAsync(jobs);
        _scenarios.Setup(r => r.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Scenario.Create("a", null, DemoScripts.HelloGuide(), start)]);
        _queue.SetupGet(q => q.PendingCount).Returns(3);

        var runtime = new AppRuntimeInfo(_clock.Object);
        var service = new StatsService(_jobs.Object, _scenarios.Object, _queue.Object, runtime, _clock.Object);

        var stats = await service.GetAsync();

        Assert.Equal(4, stats.TotalJobs);
        Assert.Equal(2, stats.JobsByStatus["Succeeded"]);
        Assert.Equal(1, stats.JobsByStatus["Failed"]);
        Assert.Equal(1, stats.JobsByStatus["Queued"]);
        Assert.Equal(0, stats.JobsByStatus["Rendering"]);
        Assert.Equal(270, stats.FramesRendered);
        Assert.Equal(1500, stats.BytesProduced);
        Assert.Equal(1, stats.ScenariosStored);
        Assert.Equal(3, stats.QueueDepth);
        Assert.Equal(120, stats.UptimeSeconds, 1);
    }

    private static RenderJob SucceededJob(int frames, long size)
    {
        var now = DateTimeOffset.UtcNow;
        var job = RenderJob.Create("ok", RenderSource.Inline, null, OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), now);
        job.MarkRendering(now);
        job.MarkEncoding(now);
        job.MarkSucceeded("f.mp4", size, frames, now);
        return job;
    }

    private static RenderJob FailedJob()
    {
        var now = DateTimeOffset.UtcNow;
        var job = RenderJob.Create("bad", RenderSource.Inline, null, OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), now);
        job.MarkFailed("упало", now);
        return job;
    }

    private static RenderJob QueuedJob() => RenderJob.Create("pending", RenderSource.Inline, null, OutputFormat.Mp4,
        RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), DateTimeOffset.UtcNow);
}

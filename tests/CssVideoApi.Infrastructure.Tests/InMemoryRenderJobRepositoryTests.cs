using CssVideoApi.Application.Services;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Persistence;

namespace CssVideoApi.Infrastructure.Tests;

public class InMemoryRenderJobRepositoryTests
{
    private readonly InMemoryRenderJobRepository _repository = new();

    private static RenderJob NewJob(int minuteOffset, RenderStatus status = RenderStatus.Queued)
    {
        var now = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero).AddMinutes(minuteOffset);
        var job = RenderJob.Create($"задача {minuteOffset}", RenderSource.Inline, null,
            OutputFormat.Mp4, RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), now);
        if (status != RenderStatus.Queued)
        {
            job.MarkRendering(now);
            if (status == RenderStatus.Failed)
            {
                job.MarkFailed("упало", now);
            }
        }

        return job;
    }

    [Fact]
    public async Task ListAsync_OrdersByCreatedDescending()
    {
        await _repository.AddAsync(NewJob(0));
        await _repository.AddAsync(NewJob(1));
        await _repository.AddAsync(NewJob(2));

        var list = await _repository.ListAsync();

        Assert.Equal([2, 1, 0], list.Select(j => int.Parse(j.Name.Split(' ')[1])));
    }

    [Fact]
    public async Task ListAsync_FiltersByStatus()
    {
        await _repository.AddAsync(NewJob(0, RenderStatus.Failed));
        await _repository.AddAsync(NewJob(1, RenderStatus.Queued));
        await _repository.AddAsync(NewJob(2, RenderStatus.Queued));

        var failed = await _repository.ListAsync(RenderStatus.Failed);
        var queued = await _repository.ListAsync(RenderStatus.Queued);

        Assert.Single(failed);
        Assert.Equal(2, queued.Count);
    }

    [Fact]
    public async Task Update_MutatesSameReference()
    {
        var job = NewJob(0);
        await _repository.AddAsync(job);

        job.MarkRendering(job.CreatedAtUtc);
        await _repository.UpdateAsync(job);

        var loaded = await _repository.GetAsync(job.Id);
        Assert.Equal(RenderStatus.Rendering, loaded!.Status);
    }

    [Fact]
    public async Task Delete_RemovesJob()
    {
        var job = NewJob(0);
        await _repository.AddAsync(job);

        await _repository.DeleteAsync(job.Id);

        Assert.Null(await _repository.GetAsync(job.Id));
    }
}

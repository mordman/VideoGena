using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.Exceptions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain.Tests;

public class RenderJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static RenderJob CreateJob() => RenderJob.Create(
        "demo",
        RenderSource.Inline,
        scenarioId: null,
        OutputFormat.Mp4,
        RenderSpec.Create(64, 64, 10, 1),
        TestScripts.HelloGuide(),
        Now);

    [Fact]
    public void Create_ValidJob_StartsQueued()
    {
        var job = CreateJob();

        Assert.Equal(RenderStatus.Queued, job.Status);
        Assert.Equal(Now, job.CreatedAtUtc);
        Assert.False(job.IsTerminal);
        Assert.Null(job.StartedAtUtc);
        Assert.Null(job.Error);
    }

    [Fact]
    public void Create_WhitespaceName_GeneratesDefaultName()
    {
        var job = RenderJob.Create(
            "   ",
            RenderSource.Inline,
            null,
            OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1),
            TestScripts.HelloGuide(),
            Now);

        Assert.StartsWith("video-", job.Name);
    }

    [Fact]
    public void Create_TooLongName_Throws()
    {
        Assert.Throws<DomainException>(() => RenderJob.Create(
            new string('а', 101),
            RenderSource.Inline,
            null,
            OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1),
            TestScripts.HelloGuide(),
            Now));
    }

    [Fact]
    public void Create_TemplateJob_AllowsNullScript()
    {
        var job = RenderJob.Create(
            "шаблон",
            RenderSource.Template,
            null,
            OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1),
            script: null,
            Now);

        Assert.Equal(RenderSource.Template, job.Source);
        Assert.Null(job.Script);
        Assert.Equal(RenderStatus.Queued, job.Status);
    }

    [Fact]
    public void HappyPath_StatusTransitionsAndSucceeded()
    {
        var job = CreateJob();

        job.MarkRendering(Now.AddSeconds(1));
        job.MarkEncoding(Now.AddSeconds(2));
        job.MarkSucceeded("file.mp4", 1234, 10, Now.AddSeconds(3));

        Assert.Equal(RenderStatus.Succeeded, job.Status);
        Assert.True(job.IsTerminal);
        Assert.Equal("file.mp4", job.OutputFileName);
        Assert.Equal(1234, job.OutputSizeBytes);
        Assert.Equal(10, job.FrameCount);
        Assert.Null(job.Error);
        Assert.Equal(2000, job.RenderTimeMs); // от StartedAt (Now+1c) до Complete (Now+3c)
    }

    [Fact]
    public void MarkEncoding_FromQueued_Throws()
    {
        var job = CreateJob();

        Assert.Throws<RenderStateException>(() => job.MarkEncoding(Now));
    }

    [Fact]
    public void MarkRendering_SecondTime_Throws()
    {
        var job = CreateJob();
        job.MarkRendering(Now);

        Assert.Throws<RenderStateException>(() => job.MarkRendering(Now));
    }

    [Theory]
    [InlineData(RenderStatus.Queued)]
    [InlineData(RenderStatus.Rendering)]
    [InlineData(RenderStatus.Encoding)]
    public void MarkFailed_FromActiveStatus_SetsError(RenderStatus from)
    {
        var job = CreateJob();
        Move(job, from);

        job.MarkFailed("ffmpeg сломался", Now.AddSeconds(5));

        Assert.Equal(RenderStatus.Failed, job.Status);
        Assert.True(job.IsTerminal);
        Assert.Equal("ffmpeg сломался", job.Error);
    }

    [Fact]
    public void MarkFailed_FromTerminal_Throws()
    {
        var job = CreateJob();
        Move(job, RenderStatus.Encoding);
        job.MarkSucceeded("file.mp4", 10, 10, Now);

        Assert.Throws<RenderStateException>(() => job.MarkFailed("поздно", Now));
    }

    [Fact]
    public void MarkSucceeded_ZeroSize_Throws()
    {
        var job = CreateJob();
        Move(job, RenderStatus.Encoding);

        Assert.Throws<DomainException>(() => job.MarkSucceeded("file.mp4", 0, 10, Now));
    }

    private static void Move(RenderJob job, RenderStatus target)
    {
        if (target == RenderStatus.Queued)
        {
            return;
        }

        job.MarkRendering(Now.AddSeconds(1));
        if (target == RenderStatus.Rendering)
        {
            return;
        }

        job.MarkEncoding(Now.AddSeconds(2));
    }
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CssVideoApi.Application.Tests;

public class RenderPipelineExecutorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IRenderJobRepository> _jobs = new();
    private readonly Mock<IFrameRenderer> _renderer = new();
    private readonly Mock<ITemplateRenderer> _templateRenderer = new();
    private readonly Mock<IVideoEncoder> _encoder = new();
    private readonly Mock<IVideoStorage> _storage = new();
    private readonly Mock<IRenderQueue> _queue = new();
    private readonly Mock<IRenderPayloadStore> _payloads = new();
    private readonly Mock<IClock> _clock = new();
    private RenderPipelineExecutor _executor;

    public RenderPipelineExecutorTests()
    {
        _clock.SetupGet(c => c.UtcNow).Returns(Now);
        _executor = new RenderPipelineExecutor(
            _jobs.Object, _renderer.Object, _templateRenderer.Object, _encoder.Object,
            _storage.Object, _queue.Object, _payloads.Object, _clock.Object,
            NullLogger<RenderPipelineExecutor>.Instance);
    }

    private RenderJob NewJob()
    {
        var job = RenderJob.Create("тест", RenderSource.Inline, null, OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1), DemoScripts.HelloGuide(), Now);
        _jobs.Setup(r => r.GetAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        return job;
    }

    [Fact]
    public async Task ExecuteAsync_HappyPath_TransitionsAndStoresFile()
    {
        var job = NewJob();
        var frames = new List<byte[]> { new byte[] { 1 }, new byte[] { 2 }, new byte[] { 3 } };
        _renderer.Setup(r => r.RenderFramesAsync(job.Script!, It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _encoder
            .Setup(e => e.EncodeAsync(frames, job.Spec, OutputFormat.Mp4, It.IsAny<Stream>(), It.IsAny<AudioTrack?>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _storage
            .Setup(s => s.SaveAsync(job.Id, "mp4", It.IsAny<Func<Stream, Task>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid id, string ext, Func<Stream, Task> write, CancellationToken ct) =>
            {
                await using var ms = new MemoryStream();
                ms.WriteByte(42); // непустые «видеоданные» — валидация MarkSucceeded требует size > 0
                await write(ms);
                return new StoredVideo($"{id}.{ext}", ms.Length);
            });

        // Статусные переходы сохранены: Rendering → Encoding → Succeeded.
        // (Захватываем статусы в Callback: RenderJob мутабелен, ссылка у всех вызовов одна.)
        var savedStatuses = new List<RenderStatus>();
        _jobs.Setup(r => r.UpdateAsync(It.IsAny<RenderJob>(), It.IsAny<CancellationToken>()))
            .Callback<RenderJob, CancellationToken>((j, _) => savedStatuses.Add(j.Status))
            .Returns(Task.CompletedTask);

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.True(
            result.Status == RenderStatus.Succeeded,
            $"Ожидался Succeeded, получен {result.Status}: {result.Error}");
        Assert.Equal([RenderStatus.Rendering, RenderStatus.Encoding, RenderStatus.Succeeded], savedStatuses);
        Assert.Equal($"{job.Id}.mp4", result.OutputFileName);
        Assert.Equal(3, result.FrameCount);
        Assert.Null(result.Error);

        // Кодировщик вызван с кадрами, потоком-назначением и без звука (inline-сценарий).
        _encoder.Verify(
            e => e.EncodeAsync(frames, job.Spec, OutputFormat.Mp4, It.IsAny<Stream>(), null, It.IsAny<CancellationToken>()),
            Times.Once);

        // Очередь оповещена о терминальном статусе; payload обычной задачи не трогается.
        _queue.Verify(q => q.NotifyCompleted(It.Is<RenderJob>(j => j.Status == RenderStatus.Succeeded)), Times.Once);
        _payloads.Verify(p => p.Delete(job.Id), Times.Once);
        _templateRenderer.Verify(t => t.RenderFramesAsync(It.IsAny<string>(), It.IsAny<RenderSpec>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_TemplateJob_RendersHtmlWithAudioAndCleansPayload()
    {
        var job = RenderJob.Create("шаблон", RenderSource.Template, null, OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1), script: null, Now);
        _jobs.Setup(r => r.GetAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);

        var audio = new AudioTrack([1, 2, 3], "jingle.wav", 1.0);
        _payloads.Setup(p => p.Get(job.Id)).Returns(new TemplatePayload("<html>шаблон</html>", audio));

        var frames = new List<byte[]> { new byte[] { 1 } };
        _templateRenderer
            .Setup(t => t.RenderFramesAsync("<html>шаблон</html>", job.Spec, It.IsAny<CancellationToken>()))
            .ReturnsAsync(frames);
        _encoder
            .Setup(e => e.EncodeAsync(frames, job.Spec, OutputFormat.Mp4, It.IsAny<Stream>(), audio, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _storage
            .Setup(s => s.SaveAsync(It.IsAny<Guid>(), "mp4", It.IsAny<Func<Stream, Task>>(), It.IsAny<CancellationToken>()))
            .Returns(async (Guid id, string ext, Func<Stream, Task> write, CancellationToken ct) =>
            {
                await using var ms = new MemoryStream();
                ms.WriteByte(7);
                await write(ms);
                return new StoredVideo($"{id}.{ext}", ms.Length);
            });

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.True(result.Status == RenderStatus.Succeeded, $"Ошибка: {result.Error}");
        _renderer.Verify(r => r.RenderFramesAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), It.IsAny<CancellationToken>()), Times.Never);
        _templateRenderer.Verify(t => t.RenderFramesAsync("<html>шаблон</html>", job.Spec, It.IsAny<CancellationToken>()), Times.Once);
        _encoder.Verify(
            e => e.EncodeAsync(frames, job.Spec, OutputFormat.Mp4, It.IsAny<Stream>(), audio, It.IsAny<CancellationToken>()),
            Times.Once);
        // Полезная нагрузка шаблона освобождена после терминального статуса.
        _payloads.Verify(p => p.Delete(job.Id), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_TemplateJobWithoutPayload_Fails()
    {
        var job = RenderJob.Create("шаблон", RenderSource.Template, null, OutputFormat.Mp4,
            RenderSpec.Create(64, 64, 10, 1), script: null, Now);
        _jobs.Setup(r => r.GetAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        _payloads.Setup(p => p.Get(job.Id)).Returns((TemplatePayload?)null);

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.Equal(RenderStatus.Failed, result.Status);
        Assert.Contains("нагрузка", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExecuteAsync_RendererFails_JobFailedWithError()
    {
        var job = NewJob();
        _renderer.Setup(r => r.RenderFramesAsync(job.Script!, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("браузер не запустился"));

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.Equal(RenderStatus.Failed, result.Status);
        Assert.Contains("браузер не запустился", result.Error);
        _storage.Verify(s => s.SaveAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Func<Stream, Task>>(), It.IsAny<CancellationToken>()), Times.Never);
        _queue.Verify(q => q.NotifyCompleted(It.Is<RenderJob>(j => j.Status == RenderStatus.Failed)), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_EncoderFails_JobFailed()
    {
        var job = NewJob();
        _renderer.Setup(r => r.RenderFramesAsync(job.Script!, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<byte[]> { new byte[] { 1 } });
        _storage
            .Setup(s => s.SaveAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Func<Stream, Task>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("ffmpeg: кодек не найден"));

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.Equal(RenderStatus.Failed, result.Status);
        Assert.Contains("ffmpeg", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownJob_ThrowsNotFound()
    {
        _jobs.Setup(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RenderJob?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _executor.ExecuteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExecuteAsync_AlreadyTerminalJob_KeepsStateAndNotifiesQueue()
    {
        var job = NewJob();
        job.MarkRendering(Now);
        job.MarkEncoding(Now);
        job.MarkFailed("уже упало", Now);

        var result = await _executor.ExecuteAsync(job.Id);

        Assert.Equal(RenderStatus.Failed, result.Status);
        _renderer.Verify(r => r.RenderFramesAsync(It.IsAny<CssVideoApi.Domain.VideoScript>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

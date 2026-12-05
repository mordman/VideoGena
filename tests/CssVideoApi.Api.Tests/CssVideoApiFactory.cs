using System.Net.Http.Json;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CssVideoApi.Api.Tests;

/// <summary>
/// Фабрика приложения: настоящие контроллеры, очередь и воркер,
/// но IFrameRenderer/ITemplateRenderer/IVideoEncoder/IAudioProbe подменены фейками —
/// тесты не требуют браузера, ffmpeg и ffprobe.
/// </summary>
public sealed class CssVideoApiFactory : WebApplicationFactory<Program>
{
    public FakeFrameRenderer Renderer { get; } = new();

    public FakeTemplateRenderer TemplateRenderer { get; } = new();

    public FakeVideoEncoder Encoder { get; } = new();

    /// <summary>Длительность «звука», которую репортит фейковый ffprobe.</summary>
    public double AudioDurationSeconds { get; set; } = 2.5;

    public string StorageRoot { get; } = Path.Combine(
        Path.GetTempPath(), $"cssvideo-api-tests-{Guid.NewGuid():N}");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Storage:Root"] = StorageRoot,
                ["Render:SyncWaitTimeoutSeconds"] = "30",
                ["SeedDemoScenario"] = "true",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IFrameRenderer>();
            services.AddSingleton<IFrameRenderer>(Renderer);
            services.RemoveAll<ITemplateRenderer>();
            services.AddSingleton<ITemplateRenderer>(TemplateRenderer);
            services.RemoveAll<IVideoEncoder>();
            services.AddSingleton<IVideoEncoder>(Encoder);
            services.RemoveAll<IAudioProbe>();
            services.AddSingleton<IAudioProbe>(new FakeAudioProbe(() => AudioDurationSeconds));
        });
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (Directory.Exists(StorageRoot))
            {
                Directory.Delete(StorageRoot, recursive: true);
            }
        }
        catch (IOException)
        {
            // временный каталог теста
        }

        base.Dispose(disposing);
    }
}

public sealed class FakeFrameRenderer : IFrameRenderer
{
    // 2×2 красный PNG.
    public byte[] Frame { get; set; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==");

    /// <summary>
    /// Управляемый шлюз: пока не завершён, рендер «висит» в статусе Rendering —
    /// для тестов 409 на /content. null — рендер выполняется мгновенно.
    /// </summary>
    public TaskCompletionSource? RenderGate { get; set; }

    public async Task<IReadOnlyList<byte[]>> RenderFramesAsync(VideoScript script, CancellationToken cancellationToken = default)
    {
        if (RenderGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        return Enumerable.Range(0, script.Spec.FrameCount).Select(_ => Frame).ToList();
    }

    public async Task<byte[]> RenderFrameAsync(VideoScript script, double timeSeconds, CancellationToken cancellationToken = default)
    {
        if (RenderGate is { } gate)
        {
            await gate.Task.WaitAsync(cancellationToken);
        }

        return Frame;
    }

    public Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new ComponentHealth(true, "Fake renderer: готов"));
}

public sealed class FakeVideoEncoder : IVideoEncoder
{
    public byte[] VideoBytes { get; set; } = "FAKE-VIDEO-CONTENT"u8.ToArray();

    public async Task EncodeAsync(
        IReadOnlyList<byte[]> pngFrames,
        Domain.ValueObjects.RenderSpec spec,
        Domain.ValueObjects.OutputFormat format,
        Stream destination,
        AudioTrack? audio = null,
        CancellationToken cancellationToken = default)
    {
        // «Звук» дописываем в начало фейкового видео — тесты проверяют, что дорожка дошла.
        if (audio is not null)
        {
            await destination.WriteAsync("AUDIO+"u8.ToArray(), cancellationToken);
        }

        await destination.WriteAsync(VideoBytes, cancellationToken);
        await destination.FlushAsync(cancellationToken);
    }

    public Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new ComponentHealth(true, "Fake encoder: готов"));
}

public sealed class FakeTemplateRenderer : ITemplateRenderer
{
    // 2×2 красный PNG (тот же, что у FakeFrameRenderer).
    public byte[] Frame { get; set; } = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAFklEQVR4nGP8z8DAwMDAxMDAwMDAAAANHQEDasKb6QAAAABJRU5ErkJggg==");

    public string? LastHtml { get; private set; }

    public Task<IReadOnlyList<byte[]>> RenderFramesAsync(string html, Domain.ValueObjects.RenderSpec spec, CancellationToken cancellationToken = default)
    {
        LastHtml = html;
        return Task.FromResult<IReadOnlyList<byte[]>>(
            Enumerable.Range(0, spec.FrameCount).Select(_ => Frame).ToList());
    }

    public Task<byte[]> RenderFrameAsync(string html, Domain.ValueObjects.RenderSpec spec, double timeSeconds, CancellationToken cancellationToken = default)
    {
        LastHtml = html;
        return Task.FromResult(Frame);
    }

    public Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(new ComponentHealth(true, "Fake template renderer: готов"));
}

/// <summary>Фейковый ffprobe: возвращает настроенную длительность звука.</summary>
public sealed class FakeAudioProbe(Func<double> duration) : IAudioProbe
{
    public int ProbeCalls { get; private set; }

    public Task<double> ProbeDurationAsync(AudioTrack audio, CancellationToken cancellationToken = default)
    {
        ProbeCalls++;
        return Task.FromResult(duration());
    }
}

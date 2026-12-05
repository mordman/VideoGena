using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Кодирование последовательности PNG-кадров в видео (ffmpeg).
/// Если передан звук, он mux'ится в видео и приводится к длине видеодорожки
/// (тишина досыпается apad'ом, лишнее срезается -shortest).
/// </summary>
public interface IVideoEncoder
{
    /// <summary>Пишет готовое видео в <paramref name="destination"/>.</summary>
    Task EncodeAsync(
        IReadOnlyList<byte[]> pngFrames,
        RenderSpec spec,
        OutputFormat format,
        Stream destination,
        AudioTrack? audio = null,
        CancellationToken cancellationToken = default);

    /// <summary>Проверка доступности кодировщика (ffmpeg найден и запускается).</summary>
    Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default);
}

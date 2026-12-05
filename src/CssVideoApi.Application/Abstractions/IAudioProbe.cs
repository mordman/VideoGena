namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Аудио-дорожка рендера: содержимое, имя файла и длительность (секунды).
/// </summary>
public sealed record AudioTrack(byte[] Content, string FileName, double DurationSeconds);

/// <summary>
/// Измерение длительности аудио (ffprobe). Используется, чтобы
/// «звук соответствовал видео»: без явной duration видео берёт длину звука.
/// </summary>
public interface IAudioProbe
{
    /// <summary>Длительность аудио в секундах. Кидает InvalidOperationException при ошибке разбора.</summary>
    Task<double> ProbeDurationAsync(AudioTrack audio, CancellationToken cancellationToken = default);
}

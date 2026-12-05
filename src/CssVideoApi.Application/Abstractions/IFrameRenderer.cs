using CssVideoApi.Domain;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Детерминированный рендер CSS-сцены: для момента времени t возвращает PNG-кадр.
/// Реализация (PlaywrightFrameRenderer) ставит страницу в точное состояние
/// таймлайна и снимает скриншот — аналог timecut из руководства.
/// </summary>
public interface IFrameRenderer
{
    /// <summary>Все кадры видео от 0 до duration с шагом 1/fps.</summary>
    Task<IReadOnlyList<byte[]>> RenderFramesAsync(VideoScript script, CancellationToken cancellationToken = default);

    /// <summary>Один кадр в момент времени t (секунды) — для превью.</summary>
    Task<byte[]> RenderFrameAsync(VideoScript script, double timeSeconds, CancellationToken cancellationToken = default);

    /// <summary>Проверка доступности движка (браузер найден и запускается).</summary>
    Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default);
}

/// <summary>Состояние одного компонента для /api/health.</summary>
public sealed record ComponentHealth(bool Ok, string Detail);

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Рендер кадра из готового HTML-шаблона (после подстановки данных):
/// headless Chromium ставит страницу в момент времени t и снимает кадр.
/// Детерминированность: шаблон может определить свой window.__seek(t);
/// иначе используется generic-драйвер — пауза всех CSS-анимаций + currentTime = t·1000.
/// </summary>
public interface ITemplateRenderer
{
    /// <summary>Все кадры видео от 0 до duration с шагом 1/fps.</summary>
    Task<IReadOnlyList<byte[]>> RenderFramesAsync(string html, RenderSpec spec, CancellationToken cancellationToken = default);

    /// <summary>Один кадр в момент времени t (секунды) — для превью.</summary>
    Task<byte[]> RenderFrameAsync(string html, RenderSpec spec, double timeSeconds, CancellationToken cancellationToken = default);

    /// <summary>Проверка доступности движка.</summary>
    Task<ComponentHealth> CheckHealthAsync(CancellationToken cancellationToken = default);
}

using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Превью-кадр шаблона без рендера всего ролика:
/// POST /api/template-videos/preview — те же multipart-части + поле t.
/// Длительность (и window.__duration) вычисляется по тем же правилам, что и при рендере,
/// поэтому превью-кадр совпадает с кадром будущего видео.
/// </summary>
public sealed class TemplatePreviewService(TemplatePreparer preparer, ITemplateRenderer renderer)
{
    public async Task<byte[]> RenderPreviewAsync(TemplateRenderInput input, double t, CancellationToken cancellationToken = default)
    {
        var prepared = await preparer.PrepareAsync(input, cancellationToken);

        if (t < 0 || t > prepared.Spec.DurationSeconds)
        {
            throw new ValidationException(
                [$"t должен быть в диапазоне 0–{prepared.Spec.DurationSeconds:0.###} секунд (получено {t:0.###})."]);
        }

        var clamped = Math.Min(t, Math.Max(0, prepared.Spec.DurationSeconds - prepared.Spec.FrameStepSeconds));
        return await renderer.RenderFrameAsync(prepared.Html, prepared.Spec, clamped, cancellationToken);
    }
}

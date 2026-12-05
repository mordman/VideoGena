using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Domain;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Превью-кадры: /api/preview — PNG конкретного момента видео без рендера всего ролика.
/// </summary>
public sealed class PreviewService(ScriptResolver scriptResolver, IFrameRenderer renderer)
{
    public async Task<byte[]> RenderPreviewAsync(PreviewRequest request, CancellationToken cancellationToken = default)
    {
        var resolved = await scriptResolver.ResolveAsync(request.ScenarioId, request.Script, cancellationToken);

        var t = request.T ?? 0;
        if (t < 0 || t > resolved.Script.Spec.DurationSeconds)
        {
            throw new ValidationException(
                [$"t должен быть в диапазоне 0–{resolved.Script.Spec.DurationSeconds:0.###} секунд (получено {t:0.###})."]);
        }

        // Для t == duration показываем последний кадр (сцена [start; end) могла закончиться).
        var clamped = Math.Min(t, resolved.Script.Spec.DurationSeconds - resolved.Script.Spec.FrameStepSeconds);
        if (clamped < 0)
        {
            clamped = 0;
        }

        return await renderer.RenderFrameAsync(resolved.Script, clamped, cancellationToken);
    }
}

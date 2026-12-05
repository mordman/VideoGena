using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CssVideoApi.Domain;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// Собирает автономную HTML-страницу «сцены» по сценарию:
/// стили #stage/#scene из руководства, @keyframes каталога и детерминированный
/// драйвер window.__seek(t), который ставит CSS-анимацию в точное время t
/// через Web Animations API (pause + currentTime) — кадр зависит только от t,
/// а не от системных часов. Это серверный аналог timecut.
/// </summary>
public sealed partial class StageHtmlBuilder
{
    /// <summary>Полный HTML для headless-браузера.</summary>
    public string Build(VideoScript script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var keyframes = BuildKeyframes();
        var payload = JsonSerializer.Serialize(
            new StagePayload(
                script.Spec.Width,
                script.Spec.Height,
                script.Spec.Fps,
                script.Spec.DurationSeconds,
                script.Background,
                script.Scenes.Select(s => new StageScene(
                    s.Text,
                    s.Start,
                    s.End,
                    s.Animation,
                    s.Color,
                    s.FontSize,
                    s.Background)).ToList()),
            PayloadJsonOptions);

        return $$"""
            <!DOCTYPE html>
            <html lang="ru">
            <head>
            <meta charset="utf-8">
            <style>
              html, body { margin: 0; padding: 0; }
              #stage {
                width: {{script.Spec.Width}}px;
                height: {{script.Spec.Height}}px;
                background: {{script.Background}};
                overflow: hidden;
                position: relative;
              }
              #scene {
                position: absolute;
                inset: 0;
                display: flex;
                align-items: center;
                justify-content: center;
                text-align: center;
                box-sizing: border-box;
                padding: 0 4%;
                color: #ffffff;
                font-size: 96px;
                font-weight: 700;
                font-family: 'Segoe UI', 'DejaVu Sans', 'Liberation Sans', Arial, sans-serif;
                white-space: pre-wrap;
                word-break: break-word;
              }
            {{keyframes}}
            </style>
            </head>
            <body>
            <div id="stage"><div id="scene"></div></div>
            <script>
            window.__script = {{payload}};
            window.__seek = function (t) {
              var data = window.__script;
              var stage = document.getElementById('stage');
              var el = document.getElementById('scene');
              var scenes = data.scenes || [];
              var scene = null;
              for (var i = 0; i < scenes.length; i++) {
                if (t >= scenes[i].start && t < scenes[i].end) { scene = scenes[i]; break; }
              }
              if (!scene) {
                el.dataset.cur = '';
                el.textContent = '';
                el.className = '';
                el.style.cssText = '';
                stage.style.background = data.background || '#111111';
                return;
              }
              var signature = scene.animation + '|' + scene.text + '|' + (scene.color || '') + '|' +
                               (scene.fontSize || '') + '|' + (scene.background || '');
              if (el.dataset.cur !== signature) {
                el.dataset.cur = signature;
                el.textContent = scene.text;
                el.className = '';
                el.style.cssText = '';
                if (scene.color) { el.style.color = scene.color; }
                if (scene.fontSize) { el.style.fontSize = scene.fontSize + 'px'; }
                stage.style.background = scene.background || data.background || '#111111';
                void el.offsetWidth; /* reflow — перезапуск CSS-анимации */
                el.classList.add('anim-' + scene.animation);
              }
              /* Детерминированный seek: кадр зависит только от t. */
              var localMs = (t - scene.start) * 1000;
              document.getAnimations().forEach(function (animation) {
                animation.pause();
                animation.currentTime = Math.max(0, localMs);
              });
            };
            window.__seek(0);
            </script>
            </body>
            </html>
            """;
    }

    /// <summary>@keyframes + .anim-классы для каждой анимации каталога.</summary>
    private static string BuildKeyframes()
    {
        var css = new StringBuilder();
        foreach (var animation in AnimationCatalog.All)
        {
            var animCss = CssAnimations.GetRequired(animation.Name);
            css.AppendLine(animCss.Keyframes);
            css.AppendLine(
                $".anim-{animation.Name} {{ animation: {animation.Name} {animation.DurationMs}ms {animCss.Easing} forwards; }}");
        }

        return css.ToString().TrimEnd();
    }

    // ---- JSON-схема страницы: camelCase, null-поля скрыты;
    // кодировка по умолчанию экранирует <, > и & — безопасно для <script>. ----

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed record StageScene(
        string Text,
        double Start,
        double End,
        string Animation,
        string? Color,
        int? FontSize,
        string? Background);

    private sealed record StagePayload(
        int Width,
        int Height,
        int Fps,
        double Duration,
        string Background,
        List<StageScene> Scenes);
}

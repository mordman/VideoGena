using CssVideoApi.Domain;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// CSS @keyframes для каждой анимации каталога (инфраструктура знает CSS,
/// домен — только имена и длительности). Ключ — имя анимации из <see cref="AnimationCatalog"/>.
/// </summary>
public static class CssAnimations
{
    public sealed record AnimationCss(string Keyframes, string Easing);

    public static readonly IReadOnlyDictionary<string, AnimationCss> ByName = new Dictionary<string, AnimationCss>
    {
        ["fadeIn"] = new(
            "@keyframes fadeIn { from { opacity: 0 } to { opacity: 1 } }",
            "ease"),

        ["fadeOut"] = new(
            "@keyframes fadeOut { from { opacity: 1 } to { opacity: 0 } }",
            "ease"),

        ["slideIn"] = new(
            "@keyframes slideIn { from { transform: translateX(-100%) } to { transform: translateX(0) } }",
            "cubic-bezier(.22,.68,.36,1)"),

        ["slideInRight"] = new(
            "@keyframes slideInRight { from { transform: translateX(100%) } to { transform: translateX(0) } }",
            "cubic-bezier(.22,.68,.36,1)"),

        ["slideUp"] = new(
            "@keyframes slideUp { from { transform: translateY(100%) } to { transform: translateY(0) } }",
            "cubic-bezier(.22,.68,.36,1)"),

        ["slideDown"] = new(
            "@keyframes slideDown { from { transform: translateY(-100%) } to { transform: translateY(0) } }",
            "cubic-bezier(.22,.68,.36,1)"),

        ["zoomIn"] = new(
            "@keyframes zoomIn { from { transform: scale(.3); opacity: 0 } to { transform: scale(1); opacity: 1 } }",
            "ease"),

        ["zoomOut"] = new(
            "@keyframes zoomOut { from { transform: scale(1.6); opacity: 0 } to { transform: scale(1); opacity: 1 } }",
            "ease"),

        ["bounceIn"] = new(
            """
            @keyframes bounceIn {
              0%   { transform: scale(.3);   opacity: 0 }
              45%  { transform: scale(1.1);  opacity: 1 }
              60%  { transform: scale(.95) }
              75%  { transform: scale(1.03) }
              100% { transform: scale(1) }
            }
            """,
            "ease-in-out"),

        ["flipIn"] = new(
            "@keyframes flipIn { from { transform: rotateX(90deg); opacity: 0 } to { transform: rotateX(0); opacity: 1 } }",
            "ease"),

        ["blurIn"] = new(
            "@keyframes blurIn { from { filter: blur(24px); opacity: 0 } to { filter: blur(0); opacity: 1 } }",
            "ease"),
    };

    /// <summary>Достаёт CSS; выбрасывает InvalidOperationException при опечатке в каталоге (баг инфраструктуры).</summary>
    public static AnimationCss GetRequired(string animationName)
    {
        if (!ByName.TryGetValue(animationName, out var css))
        {
            throw new InvalidOperationException(
                $"Для анимации '{animationName}' не определён CSS. Имена CssAnimations должны совпадать с AnimationCatalog.");
        }

        return css;
    }
}

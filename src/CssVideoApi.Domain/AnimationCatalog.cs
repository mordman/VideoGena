using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain;

/// <summary>
/// Каталог поддерживаемых CSS-анимаций. Инвариант: имена уникальны.
/// </summary>
public static class AnimationCatalog
{
    public static readonly IReadOnlyList<AnimationDefinition> All =
    [
        new("fadeIn", "Плавное появление (opacity 0 → 1)", 600),
        new("fadeOut", "Плавное исчезновение (opacity 1 → 0)", 600),
        new("slideIn", "Выезд слева (translateX −100% → 0)", 600),
        new("slideInRight", "Выезд справа (translateX +100% → 0)", 600),
        new("slideUp", "Выезд снизу (translateY +100% → 0)", 600),
        new("slideDown", "Выезд сверху (translateY −100% → 0)", 600),
        new("zoomIn", "Приближение (scale 0.3 → 1)", 700),
        new("zoomOut", "Отдаление (scale 1.6 → 1)", 700),
        new("bounceIn", "Пружинка (масштаб с отскоком)", 900),
        new("flipIn", "Переворот (rotateX 90° → 0)", 800),
        new("blurIn", "Из размытия в резкость (blur 24px → 0)", 700),
    ];

    public static bool Contains(string? name) => TryGet(name, out _);

    public static bool TryGet(string? name, out AnimationDefinition definition)
    {
        definition = All.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase))!;
        return definition is not null;
    }

    public static AnimationDefinition GetRequired(string name)
    {
        if (TryGet(name, out var definition))
        {
            return definition;
        }

        throw new ArgumentOutOfRangeException(
            nameof(name), name, $"Неизвестная анимация '{name}'. Доступные: {string.Join(", ", All.Select(a => a.Name))}.");
    }
}

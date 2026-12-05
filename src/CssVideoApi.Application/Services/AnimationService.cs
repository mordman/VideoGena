using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Mapping;
using CssVideoApi.Domain;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Каталог CSS-анимаций: GET /api/animations.
/// </summary>
public sealed class AnimationService
{
    public IReadOnlyList<AnimationDto> List() =>
        AnimationCatalog.All.Select(a => a.ToDto()).ToList();

    public AnimationDto Get(string name)
    {
        if (!AnimationCatalog.TryGet(name, out var definition))
        {
            throw new NotFoundException($"Анимация '{name}' не найдена. Доступные: {string.Join(", ", AnimationCatalog.All.Select(a => a.Name))}.");
        }

        return definition.ToDto();
    }
}

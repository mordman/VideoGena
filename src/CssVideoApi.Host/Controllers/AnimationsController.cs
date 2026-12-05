using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host.Controllers;

/// <summary>
/// Каталог CSS-анимаций, доступных в сценариях.
/// </summary>
[ApiController]
[Route("api/animations")]
[Produces("application/json")]
public sealed class AnimationsController(AnimationService animations) : ControllerBase
{
    /// <summary>Все анимации каталога.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AnimationDto>), StatusCodes.Status200OK)]
    public IActionResult List() => Ok(animations.List());

    /// <summary>Описание одной анимации.</summary>
    [HttpGet("{name}")]
    [ProducesResponseType(typeof(AnimationDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public IActionResult Get(string name) => Ok(animations.Get(name));
}

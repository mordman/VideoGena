using CssVideoApi.Domain;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Services;

/// <summary>
/// Готовые сценарии-примеры: data.json из руководства и демо для сидинга.
/// </summary>
public static class DemoScripts
{
    /// <summary>data.json из руководства: «Привет → Как дела → Пока».</summary>
    public static VideoScript HelloGuide() => VideoScript.Create(
        RenderSpec.Create(1280, 720, 30, 6),
        "#111111",
        [
            Scene.Create("Привет", 0, 2, "fadeIn"),
            Scene.Create("Как дела", 2, 4, "slideIn"),
            Scene.Create("Пока", 4, 6, "fadeOut"),
        ]);
}

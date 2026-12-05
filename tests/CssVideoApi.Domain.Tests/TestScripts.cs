using CssVideoApi.Domain;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain.Tests;

/// <summary>Валидный сценарий для тестов домена (data.json из руководства).</summary>
internal static class TestScripts
{
    public static VideoScript HelloGuide() => VideoScript.Create(
        RenderSpec.Create(1280, 720, 30, 6),
        "#111111",
        [
            Scene.Create("Привет", 0, 2, "fadeIn"),
            Scene.Create("Как дела", 2, 4, "slideIn"),
            Scene.Create("Пока", 4, 6, "fadeOut"),
        ]);
}

using CssVideoApi.Application.Dtos;

namespace CssVideoApi.Application.Tests;

/// <summary>Валидный DTO сценария (аналог data.json из руководства).</summary>
internal static class TestDto
{
    public static VideoScriptDto ValidScript() => new()
    {
        Width = 1280,
        Height = 720,
        Fps = 30,
        Duration = 6,
        Background = "#111111",
        Scenes =
        [
            new SceneDto { Text = "Привет", Start = 0, End = 2, Animation = "fadeIn" },
            new SceneDto { Text = "Как дела", Start = 2, End = 4, Animation = "slideIn" },
            new SceneDto { Text = "Пока", Start = 4, End = 6, Animation = "fadeOut" },
        ],
    };
}

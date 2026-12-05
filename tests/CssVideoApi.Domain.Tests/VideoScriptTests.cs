using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.Exceptions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Domain.Tests;

public class VideoScriptTests
{
    private static RenderSpec Spec() => RenderSpec.Create(1280, 720, 30, 6);

    [Fact]
    public void Create_ValidScript_UsesProvidedBackground()
    {
        var script = VideoScript.Create(
            Spec(),
            "#123456",
            [Scene.Create("Привет", 0, 2, "fadeIn")]);

        Assert.Equal("#123456", script.Background);
        Assert.Single(script.Scenes);
    }

    [Fact]
    public void Create_NullBackground_AppliesDefault()
    {
        var script = VideoScript.Create(
            Spec(),
            null,
            [Scene.Create("Привет", 0, 2, "fadeIn")]);

        Assert.Equal("#111111", script.Background);
    }

    [Fact]
    public void Create_EmptyScenes_Throws()
    {
        Assert.Throws<DomainException>(() => VideoScript.Create(Spec(), null, []));
    }

    [Fact]
    public void Validate_OverlappingScenes_ReportsError()
    {
        var scenes = new List<Scene>
        {
            Scene.Create("один", 0, 2.5, "fadeIn"),
            Scene.Create("два", 2, 4, "fadeIn"),
        };

        var errors = VideoScript.Validate(Spec(), null, scenes);

        Assert.Contains(errors, e => e.Contains("перекрываются"));
    }

    [Fact]
    public void Validate_GapBetweenScenes_IsAllowed()
    {
        var scenes = new List<Scene>
        {
            Scene.Create("один", 0, 1, "fadeIn"),
            Scene.Create("два", 3, 4, "fadeIn"),
        };

        var errors = VideoScript.Validate(Spec(), null, scenes);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_SceneBeyondDuration_ReportsError()
    {
        var scenes = new List<Scene> { Scene.Create("долгая", 0, 6.5, "fadeIn") };

        var errors = VideoScript.Validate(Spec(), null, scenes);

        Assert.Contains(errors, e => e.Contains("duration"));
    }

    [Fact]
    public void Validate_BadBackground_ReportsError()
    {
        var scenes = new List<Scene> { Scene.Create("текст", 0, 1, "fadeIn") };

        var errors = VideoScript.Validate(Spec(), "green", scenes);

        Assert.Contains(errors, e => e.Contains("background"));
    }
}

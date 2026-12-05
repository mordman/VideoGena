using CssVideoApi.Application.Services;
using CssVideoApi.Domain;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Rendering;

namespace CssVideoApi.Infrastructure.Tests;

public class StageHtmlBuilderTests
{
    private readonly StageHtmlBuilder _builder = new();

    private static VideoScript Script() => VideoScript.Create(
        RenderSpec.Create(1280, 720, 30, 6),
        "#123456",
        [
            Scene.Create("Привет", 0, 2, "fadeIn", "#abcdef", 120, "#654321"),
            Scene.Create("Как дела", 2, 4, "slideIn"),
        ]);

    [Fact]
    public void Build_ContainsStageSceneAndDriver()
    {
        var html = _builder.Build(Script());

        Assert.Contains("id=\"stage\"", html);
        Assert.Contains("id=\"scene\"", html);
        Assert.Contains("window.__seek", html);
        Assert.Contains("document.getAnimations()", html);
    }

    [Fact]
    public void Build_EmbedsDimensionsAndBackground()
    {
        var html = _builder.Build(Script());

        Assert.Contains("width: 1280px", html);
        Assert.Contains("height: 720px", html);
        Assert.Contains("#123456", html);
    }

    [Fact]
    public void Build_GeneratesCssForEveryCatalogAnimation()
    {
        var html = _builder.Build(Script());

        foreach (var animation in AnimationCatalog.All)
        {
            Assert.Contains($"@keyframes {animation.Name} {{", html);
            Assert.Contains($".anim-{animation.Name} {{", html);
            Assert.Contains($"{animation.DurationMs}ms", html);
        }
    }

    [Fact]
    public void Build_EmebedsSceneDataAsJson()
    {
        var html = _builder.Build(Script());

        Assert.Contains("\"animation\":\"fadeIn\"", html);
        Assert.Contains("\"fontSize\":120", html);
        Assert.Contains("\"start\":2", html);

        // Кириллица сериализуется в \u-последовательности (безопасный энкодер по умолчанию):
        // JS-движок страницы расшифровывает их сам, сверяемся тем же энкодером.
        var expectedText = System.Text.Json.JsonSerializer.Serialize("Привет");
        Assert.Contains($"\"text\":{expectedText}", html);
    }

    [Fact]
    public void Build_EscapesScriptTagInjectionFromSceneText()
    {
        var script = VideoScript.Create(
            RenderSpec.Create(64, 64, 10, 1),
            null,
            [Scene.Create("</script><script>alert('x')</script>", 0, 1, "fadeIn")]);

        var html = _builder.Build(script);

        // Единственный "</script>" в документе — закрывающий тег драйвера:
        // пользовательский текст экранируется JSON-энкодером (\u003C).
        var occurrences = html.Split("</script>").Length - 1;
        Assert.Equal(1, occurrences);
        Assert.DoesNotContain("alert('x')</script>", html);
        Assert.Contains("alert", html); // текст сцены не потерян
    }
}

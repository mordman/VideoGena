using CssVideoApi.Domain.ValueObjects;
using CssVideoApi.Infrastructure.Rendering;

namespace CssVideoApi.Infrastructure.Tests;

public class TemplateComposerTests
{
    private readonly TemplateComposer _composer = new();

    private static RenderSpec Spec(double duration = 3) => RenderSpec.Create(1280, 720, 30, duration);

    [Fact]
    public void Compose_NoData_InjectsDataAndDuration()
    {
        var html = _composer.Compose("<html><head><title>x</title></head><body></body></html>", null, Spec(4.5));

        Assert.Contains("<script>window.__data = {}; window.__duration = 4.5;</script>", html);
        // Инъекция — перед </head>.
        Assert.StartsWith("<html><head>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_SubstitutesPlaceholdersFromData()
    {
        var html = _composer.Compose(
            "<html><body><h1>{{title}}</h1><p>{{client.name}}</p></body></html>",
            """{"title":"Отчёт","client":{"name":"Иванов"}}""",
            Spec());

        Assert.Contains("<h1>Отчёт</h1>", html);
        Assert.Contains("<p>Иванов</p>", html);
        Assert.DoesNotContain("{{", html);
    }

    [Fact]
    public void Compose_SubstitutesNumbersBooleansAndArrayIndexes()
    {
        var html = _composer.Compose(
            "<html><body>{{total}} {{active}} {{items.0}} {{items.1}}</body></html>",
            """{"total":12345,"active":true,"items":["первый","второй"]}""",
            Spec());

        Assert.Contains("12345 true первый второй", html);
    }

    [Fact]
    public void Compose_NullValue_BecomesEmptyString()
    {
        var html = _composer.Compose(
            "<html><body>[{{missing}}]</body></html>",
            """{"missing":null}""",
            Spec());

        Assert.Contains("[]", html);
    }

    [Fact]
    public void Compose_InjectsDataObjectForJs()
    {
        var html = _composer.Compose(
            "<html><head></head><body></body></html>",
            """{"a":1}""",
            Spec(2));

        Assert.Contains("""window.__data = {"a":1}""", html);
        Assert.Contains("window.__duration = 2;", html);
    }

    [Fact]
    public void Compose_ScriptTagInDataValue_Escaped()
    {
        // Значение с </script> не должно ломать инъекцию и открывать XSS в странице.
        var html = _composer.Compose(
            "<html><head></head><body></body></html>",
            """{"title":"</script><script>alert(1)</script>"}""",
            Spec());

        var occurrences = html.Split("</script>").Length - 1;
        // Один закрывающий тег инъекции + один закрывающий тег из <head> если был... здесь <head> есть, инъекция одна → 1.
        Assert.Equal(1, occurrences);
        // Значение подставлено в экранированном виде (\u003C).
        Assert.Contains("""alert(1)""", html);
        Assert.DoesNotContain(""" "</script>""", html);
    }

    [Fact]
    public void Compose_NoHeadTag_PrependsInjection()
    {
        var html = _composer.Compose("<body>без head</body>", null, Spec(1));

        Assert.StartsWith("<script>window.__data", html, StringComparison.Ordinal);
        Assert.EndsWith("<body>без head</body>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Compose_InvariantDuration()
    {
        // Длительность всегда с точкой, независимо от культуры.
        var html = _composer.Compose("<body></body>", null, Spec(2.5));

        Assert.Contains("window.__duration = 2.5;", html);
    }
}

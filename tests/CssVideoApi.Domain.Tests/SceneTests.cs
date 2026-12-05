using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.Exceptions;

namespace CssVideoApi.Domain.Tests;

public class SceneTests
{
    [Fact]
    public void Create_ValidScene_ReturnsScene()
    {
        var scene = Scene.Create("Привет", 0, 2, "fadeIn", "#ffffff", 96, "#222222");

        Assert.Equal("Привет", scene.Text);
        Assert.Equal(0, scene.Start);
        Assert.Equal(2, scene.End);
        Assert.Equal("fadeIn", scene.Animation);
        Assert.Equal(2, scene.DurationSeconds);
    }

    [Fact]
    public void Create_UnknownAnimation_Throws()
    {
        Assert.Throws<DomainException>(() => Scene.Create("текст", 0, 1, "появиться"));
    }

    [Theory]
    [InlineData(-0.5, 1)]  // отрицательный start
    [InlineData(1, 1)]    // end == start
    [InlineData(2, 1)]    // end < start
    [InlineData(0, 0.01)] // короче минимальной длительности
    public void Validate_BadTimeWindow_ReportsError(double start, double end)
    {
        var errors = Scene.Validate("текст", start, end, "fadeIn", null, null, null);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Validate_TooLongText_ReportsError()
    {
        var errors = Scene.Validate(new string('а', 201), 0, 1, "fadeIn", null, null, null);

        Assert.Contains(errors, e => e.Contains("200"));
    }

    [Theory]
    [InlineData("red", false)]     // не hex
    [InlineData("#12345", false)] // неполный hex
    [InlineData("#f00", true)]
    [InlineData("#ff0000", true)]
    public void Validate_ColorFormat(string color, bool expectedValid)
    {
        var errors = Scene.Validate("текст", 0, 1, "fadeIn", color, null, null);

        Assert.Equal(!expectedValid, errors.Count > 0);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(513)]
    public void Validate_BadFontSize_ReportsError(int fontSize)
    {
        var errors = Scene.Validate("текст", 0, 1, "fadeIn", null, fontSize, null);

        Assert.NotEmpty(errors);
    }
}

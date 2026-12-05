using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Validation;

namespace CssVideoApi.Application.Tests;

public class VideoScriptValidatorTests
{
    private readonly VideoScriptValidator _validator = new();

    [Fact]
    public void Validate_ValidScript_ReturnsDomainScript()
    {
        var result = _validator.Validate(TestDto.ValidScript());

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.NotNull(result.Script);
        Assert.Equal(1280, result.Script!.Spec.Width);
        Assert.Equal(3, result.Script.Scenes.Count);
    }

    [Fact]
    public void Validate_DefaultsBackground()
    {
        var dto = TestDto.ValidScript();
        dto.Background = null;

        var result = _validator.Validate(dto);

        Assert.True(result.IsValid);
        Assert.Equal("#111111", result.Script!.Background);
    }

    [Fact]
    public void Validate_MissingRequiredFields_ReportsEach()
    {
        var dto = new VideoScriptDto();

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Null(result.Script);
        Assert.Contains(result.Errors, e => e.Contains("width"));
        Assert.Contains(result.Errors, e => e.Contains("height"));
        Assert.Contains(result.Errors, e => e.Contains("fps"));
        Assert.Contains(result.Errors, e => e.Contains("duration"));
        Assert.Contains(result.Errors, e => e.Contains("scenes"));
    }

    [Fact]
    public void Validate_OddWidth_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Width = 1281;

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("width"));
    }

    [Fact]
    public void Validate_UnknownAnimation_ReportsSceneIndex()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![1].Animation = "телепортация";

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.StartsWith("scenes[1]:") && e.Contains("телепортация"));
    }

    [Fact]
    public void Validate_OverlappingScenes_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![0].End = 3; // перекрытие со второй сценой (2–4)

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("перекрываются"));
    }

    [Fact]
    public void Validate_MissingSceneFields_ReportsSceneIndex()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![2].Start = null;
        dto.Scenes![2].Animation = null;

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.StartsWith("scenes[2]:") && e.Contains("start"));
        Assert.Contains(result.Errors, e => e.StartsWith("scenes[2]:") && e.Contains("animation"));
    }

    [Fact]
    public void Validate_EmptyScenes_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes = [];

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("хотя бы одна сцена"));
    }

    [Fact]
    public void Validate_BadColor_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![0].Color = "красный";

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("color"));
    }

    [Fact]
    public void Validate_FontSizeOutOfRange_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![0].FontSize = 4;

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("fontSize"));
    }

    [Fact]
    public void Validate_SceneBeyondDuration_ReportsError()
    {
        var dto = TestDto.ValidScript();
        dto.Scenes![2].End = 7;

        var result = _validator.Validate(dto);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("duration"));
    }
}

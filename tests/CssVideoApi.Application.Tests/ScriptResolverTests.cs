using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain.Entities;
using Moq;

namespace CssVideoApi.Application.Tests;

public class ScriptResolverTests
{
    private readonly Mock<IScenarioRepository> _scenarios = new();
    private readonly ScriptResolver _resolver;

    public ScriptResolverTests()
    {
        _resolver = new ScriptResolver(_scenarios.Object, new VideoScriptValidator());
    }

    [Fact]
    public async Task ResolveAsync_InlineScript_ReturnsValidatedScript()
    {
        var resolved = await _resolver.ResolveAsync(scenarioId: null, scriptDto: TestDto.ValidScript());

        Assert.NotNull(resolved.Script);
        Assert.Null(resolved.ScenarioId);
    }

    [Fact]
    public async Task ResolveAsync_InvalidScript_ThrowsValidation()
    {
        var dto = TestDto.ValidScript();
        dto.Fps = 0;

        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _resolver.ResolveAsync(null, dto));

        Assert.Contains(ex.Errors, e => e.Contains("fps"));
    }

    [Fact]
    public async Task ResolveAsync_BothSources_ThrowsValidation()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _resolver.ResolveAsync(Guid.NewGuid(), TestDto.ValidScript()));

        Assert.Contains(ex.Errors, e => e.Contains("одновременно"));
    }

    [Fact]
    public async Task ResolveAsync_NoSource_ThrowsValidation()
    {
        var ex = await Assert.ThrowsAsync<ValidationException>(
            () => _resolver.ResolveAsync(null, null));

        Assert.Contains(ex.Errors, e => e.Contains("script"));
    }

    [Fact]
    public async Task ResolveAsync_UnknownScenario_ThrowsNotFound()
    {
        var id = Guid.NewGuid();
        _scenarios
            .Setup(r => r.GetAsync(id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario?)null);

        await Assert.ThrowsAsync<NotFoundException>(
            () => _resolver.ResolveAsync(id, null));
    }

    [Fact]
    public async Task ResolveAsync_ScenarioId_ReturnsStoredScript()
    {
        var script = DemoScripts.HelloGuide();
        var scenario = Scenario.Create("демо", null, script, DateTimeOffset.UtcNow);
        _scenarios
            .Setup(r => r.GetAsync(scenario.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario);

        var resolved = await _resolver.ResolveAsync(scenario.Id, null);

        Assert.Same(script, resolved.Script);
        Assert.Equal(scenario.Id, resolved.ScenarioId);
    }
}

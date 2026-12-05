using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Mapping;
using CssVideoApi.Application.Services;
using CssVideoApi.Application.Validation;
using CssVideoApi.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace CssVideoApi.Application.Tests;

public class ScenarioServiceTests
{
    private readonly Mock<IScenarioRepository> _scenarios = new();
    private readonly ScenarioService _service;
    private readonly DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public ScenarioServiceTests()
    {
        var clock = new Mock<IClock>();
        clock.SetupGet(c => c.UtcNow).Returns(_now);
        _service = new ScenarioService(_scenarios.Object, new VideoScriptValidator(), clock.Object, NullLogger<ScenarioService>.Instance);
    }

    private CreateScenarioRequest ValidRequest(string name = "Демо") => new()
    {
        Name = name,
        Description = "тестовый сценарий",
        Script = TestDto.ValidScript(),
    };

    [Fact]
    public async Task CreateAsync_ValidRequest_SavesAndReturnsDto()
    {
        Scenario? added = null;
        _scenarios.Setup(r => r.AddAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()))
            .Callback<Scenario, CancellationToken>((s, _) => added = s)
            .ReturnsAsync((Scenario s, CancellationToken _) => s);

        var dto = await _service.CreateAsync(ValidRequest());

        Assert.NotNull(added);
        Assert.Equal("Демо", dto.Name);
        Assert.Equal(_now, dto.CreatedAtUtc);
        Assert.Equal(3, dto.Script.Scenes!.Count);
    }

    [Fact]
    public async Task CreateAsync_InvalidScript_ThrowsValidation()
    {
        var request = ValidRequest();
        request.Script.Fps = 0;

        var ex = await Assert.ThrowsAsync<ValidationException>(() => _service.CreateAsync(request));

        Assert.Contains(ex.Errors, e => e.Contains("fps"));
        _scenarios.Verify(r => r.AddAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ThrowsConflict()
    {
        _scenarios
            .Setup(r => r.GetByNameAsync("Демо", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Scenario.Create("Демо", null, DemoScripts.HelloGuide(), _now));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(ValidRequest()));
    }

    [Fact]
    public async Task UpdateAsync_UnknownScenario_ThrowsNotFound()
    {
        _scenarios
            .Setup(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario?)null);

        var request = new UpdateScenarioRequest { Name = "x", Script = TestDto.ValidScript() };

        await Assert.ThrowsAsync<NotFoundException>(() => _service.UpdateAsync(Guid.NewGuid(), request));
    }

    [Fact]
    public async Task UpdateAsync_NewNameTakenByOther_ThrowsConflict()
    {
        var scenario = Scenario.Create("старое", null, DemoScripts.HelloGuide(), _now);
        _scenarios
            .Setup(r => r.GetAsync(scenario.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario);
        _scenarios
            .Setup(r => r.GetByNameAsync("новое", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Scenario.Create("новое", null, DemoScripts.HelloGuide(), _now));

        var request = new UpdateScenarioRequest { Name = "новое", Script = TestDto.ValidScript() };

        await Assert.ThrowsAsync<ConflictException>(() => _service.UpdateAsync(scenario.Id, request));
    }

    [Fact]
    public async Task UpdateAsync_SameName_NoConflict()
    {
        var scenario = Scenario.Create("то же имя", null, DemoScripts.HelloGuide(), _now);
        _scenarios
            .Setup(r => r.GetAsync(scenario.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario);
        _scenarios
            .Setup(r => r.GetByNameAsync("то же имя", It.IsAny<CancellationToken>()))
            .ReturnsAsync(scenario);
        _scenarios
            .Setup(r => r.UpdateAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario s, CancellationToken _) => s);

        var request = new UpdateScenarioRequest { Name = "то же имя", Script = TestDto.ValidScript() };

        var dto = await _service.UpdateAsync(scenario.Id, request);

        Assert.Equal("то же имя", dto.Name);
    }

    [Fact]
    public async Task DeleteAsync_UnknownScenario_ThrowsNotFound()
    {
        _scenarios
            .Setup(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario?)null);

        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task SeedDemoScenarioAsync_EmptyLibrary_AddsDemo()
    {
        _scenarios
            .Setup(r => r.GetByNameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario?)null);
        _scenarios
            .Setup(r => r.AddAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Scenario s, CancellationToken _) => s);

        await _service.SeedDemoScenarioAsync();

        _scenarios.Verify(r => r.AddAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SeedDemoScenarioAsync_AlreadySeeded_DoesNothing()
    {
        _scenarios
            .Setup(r => r.GetByNameAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Scenario.Create("Демо: Привет → Как дела → Пока", null, DemoScripts.HelloGuide(), _now));

        await _service.SeedDemoScenarioAsync();

        _scenarios.Verify(r => r.AddAsync(It.IsAny<Scenario>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

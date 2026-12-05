using CssVideoApi.Application.Exceptions;
using CssVideoApi.Application.Services;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Infrastructure.Persistence;

namespace CssVideoApi.Infrastructure.Tests;

public class InMemoryScenarioRepositoryTests
{
    private readonly InMemoryScenarioRepository _repository = new();

    private static Scenario CreateScenario(string name) =>
        Scenario.Create(name, null, DemoScripts.HelloGuide(), DateTimeOffset.UtcNow);

    [Fact]
    public async Task AddAndGet_RoundTrip()
    {
        var scenario = CreateScenario("демо");

        await _repository.AddAsync(scenario);
        var loaded = await _repository.GetAsync(scenario.Id);
        var byName = await _repository.GetByNameAsync("демо");

        Assert.NotNull(loaded);
        Assert.Same(scenario, loaded);
        Assert.NotNull(byName);
    }

    [Fact]
    public async Task Add_DuplicateName_ThrowsConflict()
    {
        await _repository.AddAsync(CreateScenario("имя"));

        await Assert.ThrowsAsync<ConflictException>(() => _repository.AddAsync(CreateScenario("имя")));
    }

    [Fact]
    public async Task GetByName_CaseSensitive_DoesNotMatch()
    {
        await _repository.AddAsync(CreateScenario("Демо"));

        Assert.Null(await _repository.GetByNameAsync("демо"));
    }

    [Fact]
    public async Task Update_ReplacesVersion()
    {
        var scenario = CreateScenario("демо");
        await _repository.AddAsync(scenario);

        scenario.Update("обновлённое", null, DemoScripts.HelloGuide(), DateTimeOffset.UtcNow);
        await _repository.UpdateAsync(scenario);

        var loaded = await _repository.GetAsync(scenario.Id);
        Assert.Equal("обновлённое", loaded!.Name);
    }

    [Fact]
    public async Task Update_UnknownId_ThrowsNotFound()
    {
        var scenario = CreateScenario("демо");

        await Assert.ThrowsAsync<NotFoundException>(() => _repository.UpdateAsync(scenario));
    }

    [Fact]
    public async Task Delete_RemovesScenario()
    {
        var scenario = CreateScenario("демо");
        await _repository.AddAsync(scenario);

        await _repository.DeleteAsync(scenario.Id);

        Assert.Null(await _repository.GetAsync(scenario.Id));
        Assert.Null(await _repository.GetByNameAsync("демо"));
    }
}

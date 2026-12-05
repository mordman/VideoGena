using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CssVideoApi.Api.Tests;

public class ScenariosEndpointTests(CssVideoApiFactory factory) : IClassFixture<CssVideoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object ValidScenario(string name) => new
    {
        name,
        description = "сценарий для интеграционных тестов",
        script = new
        {
            width = 64,
            height = 64,
            fps = 10,
            duration = 1,
            scenes = new object[] { new { text = "Тест", start = 0, end = 1, animation = "zoomIn" } },
        },
    };

    [Fact]
    public async Task SeededDemoScenario_IsAvailableAfterStartup()
    {
        var scenarios = await _client.GetFromJsonAsync<JsonElement>("/api/scenarios");

        var names = scenarios.EnumerateArray()
            .Select(s => s.GetProperty("name").GetString())
            .ToList();

        Assert.Contains("Демо: Привет → Как дела → Пока", names);
    }

    [Fact]
    public async Task CreateAndGetById_RoundTrip()
    {
        var create = await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("тест-раундтрип"));

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.NotNull(create.Headers.Location);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();
        Assert.Equal("тест-раундтрип", created.GetProperty("name").GetString());

        var get = await _client.GetFromJsonAsync<JsonElement>($"/api/scenarios/{id}");
        Assert.Equal(id, get.GetProperty("id").GetGuid());
        Assert.Equal(64, get.GetProperty("script").GetProperty("width").GetInt32());
        Assert.Equal(1, get.GetProperty("script").GetProperty("scenes").GetArrayLength());
    }

    [Fact]
    public async Task Create_DuplicateName_Returns409()
    {
        await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("дубликат"));
        var second = await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("дубликат"));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Create_ScriptWithBadAnimation_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/scenarios", new
        {
            name = "плохая анимация",
            script = new
            {
                width = 64,
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "x", start = 0, end = 1, animation = "нетТакой" } },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("нетТакой"));
    }

    [Fact]
    public async Task Update_ChangesNameAndScript()
    {
        var create = await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("до обновления"));
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        var update = await _client.PutAsJsonAsync($"/api/scenarios/{id}", new
        {
            name = "после обновления",
            description = "обновлено",
            script = new
            {
                width = 128,
                height = 64,
                fps = 10,
                duration = 2,
                scenes = new object[] { new { text = "новый", start = 0, end = 2, animation = "slideUp" } },
            },
        });

        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("после обновления", updated.GetProperty("name").GetString());
        Assert.Equal(128, updated.GetProperty("script").GetProperty("width").GetInt32());
        Assert.True(updated.GetProperty("updatedAtUtc").GetDateTimeOffset() >= updated.GetProperty("createdAtUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task Delete_RemovesScenario()
    {
        var create = await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("на удаление"));
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        var delete = await _client.DeleteAsync($"/api/scenarios/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var get = await _client.GetAsync($"/api/scenarios/{id}");
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
    }

    [Fact]
    public async Task Render_ById_CreatesScenarioJob()
    {
        var create = await _client.PostAsJsonAsync("/api/scenarios", ValidScenario("на рендер"));
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetGuid();

        var render = await _client.PostAsJsonAsync($"/api/scenarios/{id}/render?wait=true", new { format = "webm" });

        Assert.Equal(HttpStatusCode.OK, render.StatusCode);
        var job = await render.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Scenario", job.GetProperty("source").GetString());
        Assert.Equal(id, job.GetProperty("scenarioId").GetGuid());
        Assert.Equal("webm", job.GetProperty("format").GetString());
        Assert.Equal("Succeeded", job.GetProperty("status").GetString());

        var download = await _client.GetAsync($"/api/videos/{job.GetProperty("id").GetGuid()}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("video/webm", download.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Render_UnknownScenario_Returns404()
    {
        var response = await _client.PostAsJsonAsync($"/api/scenarios/{Guid.NewGuid()}/render?wait=true", new { });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

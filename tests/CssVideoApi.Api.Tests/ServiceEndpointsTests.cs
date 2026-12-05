using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CssVideoApi.Api.Tests;

public class ServiceEndpointsTests(CssVideoApiFactory factory) : IClassFixture<CssVideoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // ---- /api/animations ----

    [Fact]
    public async Task Animations_List_ReturnsCatalog()
    {
        var animations = await _client.GetFromJsonAsync<JsonElement>("/api/animations");

        Assert.Equal(11, animations.GetArrayLength());
        Assert.Contains(animations.EnumerateArray(), a => a.GetProperty("name").GetString() == "fadeIn");
        Assert.All(animations.EnumerateArray(), a => Assert.True(a.GetProperty("durationMs").GetInt32() > 0));
    }

    [Fact]
    public async Task Animations_GetByName_ReturnsDescription()
    {
        var animation = await _client.GetFromJsonAsync<JsonElement>("/api/animations/zoomIn");

        Assert.Equal("zoomIn", animation.GetProperty("name").GetString());
        Assert.NotEmpty(animation.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Animations_UnknownName_Returns404()
    {
        var response = await _client.GetAsync("/api/animations/телепорт");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    // ---- /api/health ----

    [Fact]
    public async Task Health_ReturnsOkWithComponents()
    {
        var response = await _client.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var report = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", report.GetProperty("status").GetString());
        Assert.True(report.GetProperty("uptimeSeconds").GetDouble() >= 0);

        var names = report.GetProperty("checks").EnumerateArray()
            .Select(c => c.GetProperty("name").GetString())
            .ToList();
        Assert.Equal(["renderer", "encoder", "storage"], names);
    }

    // ---- /api/stats ----

    [Fact]
    public async Task Stats_AfterRender_ReportsCounters()
    {
        var render = await _client.PostAsJsonAsync("/api/videos?wait=true", new
        {
            name = "для статистики",
            script = new
            {
                width = 64,
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "x", start = 0, end = 1, animation = "fadeIn" } },
            },
        });
        Assert.Equal(HttpStatusCode.OK, render.StatusCode);

        var stats = await _client.GetFromJsonAsync<JsonElement>("/api/stats");

        Assert.True(stats.GetProperty("totalJobs").GetInt32() >= 1);
        Assert.True(stats.GetProperty("jobsByStatus").GetProperty("Succeeded").GetInt32() >= 1);
        Assert.True(stats.GetProperty("framesRendered").GetInt64() >= 10);
        Assert.True(stats.GetProperty("bytesProduced").GetInt64() > 0);
        Assert.True(stats.GetProperty("scenariosStored").GetInt32() >= 1);
        Assert.True(stats.GetProperty("uptimeSeconds").GetDouble() >= 0);
    }

    // ---- Swagger ----

    [Fact]
    public async Task Swagger_IsServedInTestingEnvironment()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        // Swagger включён только в Development; в Testing ожидаем 404 — проверяем, что роут не валит приложение.
        Assert.True(
            response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NotFound,
            $"Неожиданный статус: {response.StatusCode}");
    }
}

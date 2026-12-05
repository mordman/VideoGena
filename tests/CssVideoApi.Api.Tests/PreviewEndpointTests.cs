using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CssVideoApi.Api.Tests;

public class PreviewEndpointTests(CssVideoApiFactory factory) : IClassFixture<CssVideoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Preview_ByInlineScript_ReturnsPng()
    {
        var response = await _client.PostAsJsonAsync("/api/preview", new
        {
            t = 0.5,
            script = new
            {
                width = 64,
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "Кадр", start = 0, end = 1, animation = "fadeIn" } },
            },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal(factory.Renderer.Frame, bytes);
    }

    [Fact]
    public async Task Preview_ByScenarioId_ReturnsPng()
    {
        var scenarios = await _client.GetFromJsonAsync<JsonElement>("/api/scenarios");
        var demoId = scenarios.EnumerateArray()
            .First(s => s.GetProperty("name").GetString()!.StartsWith("Демо"))
            .GetProperty("id")
            .GetGuid();

        var response = await _client.PostAsJsonAsync("/api/preview", new { scenarioId = demoId, t = 1.2 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Preview_TimeBeyondDuration_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/preview", new
        {
            t = 99,
            script = new
            {
                width = 64,
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "x", start = 0, end = 1, animation = "fadeIn" } },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("t"));
    }

    [Fact]
    public async Task Preview_NeitherScriptNorScenario_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/preview", new { t = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Preview_UnknownScenario_Returns404()
    {
        var response = await _client.PostAsJsonAsync("/api/preview", new { scenarioId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace CssVideoApi.Api.Tests;

public class VideosEndpointTests(CssVideoApiFactory factory) : IClassFixture<CssVideoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object InlineScript(string? format = null) => new
    {
        name = "интеграционный тест",
        format,
        script = new
        {
            width = 64,
            height = 64,
            fps = 10,
            duration = 1,
            background = "#111111",
            scenes = new object[]
            {
                new { text = "Кадр", start = 0, end = 1, animation = "fadeIn" },
            },
        },
    };

    [Fact]
    public async Task Render_Wait_ReturnsSucceededWithDownload()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", InlineScript());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        Assert.Equal("mp4", job.GetProperty("format").GetString());
        Assert.Equal(10, job.GetProperty("frameCount").GetInt32()); // 1 c × 10 fps
        Assert.True(job.GetProperty("renderTimeMs").GetDouble() >= 0);

        var output = job.GetProperty("output");
        Assert.Equal($"{id}.mp4", output.GetProperty("fileName").GetString());
        Assert.Equal("/api/videos/" + id + "/content", output.GetProperty("downloadUrl").GetString());
        Assert.Equal(factory.Encoder.VideoBytes.Length, output.GetProperty("sizeBytes").GetInt64());
        Assert.Equal("video/mp4", output.GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Render_AsyncMode_Returns202AndCompletesInBackground()
    {
        var response = await _client.PostAsJsonAsync("/api/videos", InlineScript());

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal("2", response.Headers.RetryAfter?.ToString());

        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

        // Ждём терминального статуса (воркер обрабатывает задачу в фоне):
        // выходим только по Succeeded/Failed, а не по первому «не Queued».
        JsonElement final = job;
        for (
            var attempt = 0;
            attempt < 100 && final.GetProperty("status").GetString() is not ("Succeeded" or "Failed");
            attempt++)
        {
            await Task.Delay(100);
            final = await _client.GetFromJsonAsync<JsonElement>($"/api/videos/{id}");
        }

        Assert.Equal("Succeeded", final.GetProperty("status").GetString());

        var download = await _client.GetAsync($"/api/videos/{id}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("video/mp4", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            factory.Encoder.VideoBytes,
            await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Render_GifFormat_WorksEndToEnd()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", InlineScript("gif"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("gif", job.GetProperty("format").GetString());
        Assert.Equal("image/gif", job.GetProperty("output").GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Render_InvalidFormat_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", InlineScript("avi"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("avi", problem.GetProperty("errors").EnumerateArray().First().GetString());
    }

    [Fact]
    public async Task Render_UnknownJsonField_Returns400()
    {
        // Строгий JSON: опечатка "widht" не игнорируется молча.
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", new
        {
            script = new
            {
                widht = 64,
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "x", start = 0, end = 1, animation = "fadeIn" } },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Render_InvalidScript_Returns400WithFieldErrors()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", new
        {
            script = new
            {
                width = 63, // нечётная ширина
                height = 64,
                fps = 10,
                duration = 1,
                scenes = new object[] { new { text = "x", start = 2, end = 1, animation = "нетТакой" } },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = problem.GetProperty("errors").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Contains(errors, e => e!.Contains("width"));
        Assert.Contains(errors, e => e!.Contains("scenes[0]"));
    }

    [Fact]
    public async Task Render_OverlappingScenes_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", new
        {
            script = new
            {
                width = 64,
                height = 64,
                fps = 10,
                duration = 2,
                scenes = new object[]
                {
                    new { text = "a", start = 0, end = 1.5, animation = "fadeIn" },
                    new { text = "b", start = 1, end = 2, animation = "fadeIn" },
                },
            },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("перекрываются"));
    }

    [Fact]
    public async Task Content_WhileRendering_Returns409()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        factory.Renderer.RenderGate = gate;
        try
        {
            var response = await _client.PostAsJsonAsync("/api/videos", InlineScript());
            var job = await response.Content.ReadFromJsonAsync<JsonElement>();
            var id = job.GetProperty("id").GetGuid();

            var content = await _client.GetAsync($"/api/videos/{id}/content");

            Assert.Equal(HttpStatusCode.Conflict, content.StatusCode);
            Assert.Equal("application/problem+json", content.Content.Headers.ContentType?.MediaType);
        }
        finally
        {
            gate.TrySetResult();
            factory.Renderer.RenderGate = null;
        }
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var response = await _client.GetAsync($"/api/videos/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Delete_RemovesJobAndContent()
    {
        var response = await _client.PostAsJsonAsync("/api/videos?wait=true", InlineScript());
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

        var delete = await _client.DeleteAsync($"/api/videos/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/videos/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/videos/{id}/content")).StatusCode);
    }

    [Fact]
    public async Task List_FilterByStatus_ReturnsMatching()
    {
        await _client.PostAsJsonAsync("/api/videos?wait=true", InlineScript());

        var succeeded = await _client.GetFromJsonAsync<JsonElement>("/api/videos?status=succeeded");
        Assert.True(succeeded.GetArrayLength() >= 1);
        Assert.All(
            succeeded.EnumerateArray(),
            job => Assert.Equal("Succeeded", job.GetProperty("status").GetString()));

        var invalid = await _client.GetAsync("/api/videos?status=deleted");
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }
}

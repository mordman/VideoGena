using System.Net;

namespace CssVideoApi.Client.Tests;

public class CssVideoApiClientTests
{
    private readonly FakeHttpHandler _http = new();
    private readonly CssVideoApiClient _client;

    public CssVideoApiClientTests()
    {
        _client = new CssVideoApiClient(new HttpClient(_http)
        {
            BaseAddress = new Uri("http://localhost:5178/"),
        });
    }

    private void RespondJson(string json) => _http.ResponseJson = json;

    [Fact]
    public async Task GetHealthAsync_RequestsWithCorrectPathAndParses()
    {
        RespondJson("""
            { "status": "ok", "uptimeSeconds": 3.2,
              "checks": [ { "name": "renderer", "ok": true, "detail": "готов" } ] }
            """);

        var report = await _client.GetHealthAsync();

        Assert.Equal(HttpMethod.Get, _http.LastRequest!.Method);
        Assert.Equal("http://localhost:5178/api/health", _http.LastRequest.RequestUri!.ToString());
        Assert.Equal("ok", report.Status);
        Assert.Single(report.Checks!);
        Assert.True(report.Checks![0].Ok);
    }

    [Fact]
    public async Task GetStatsAsync_ParsesCounters()
    {
        RespondJson("""
            { "totalJobs": 5, "jobsByStatus": { "Succeeded": 4, "Failed": 1 },
              "scenariosStored": 2, "framesRendered": 700, "bytesProduced": 12345,
              "queueDepth": 0, "uptimeSeconds": 42 }
            """);

        var stats = await _client.GetStatsAsync();

        Assert.Equal(5, stats.TotalJobs);
        Assert.Equal(4, stats.JobsByStatus!["Succeeded"]);
        Assert.Equal(700, stats.FramesRendered);
    }

    [Fact]
    public async Task ListAnimationsAsync_GetsCatalog()
    {
        RespondJson("""
            [ { "name": "fadeIn", "description": "появление", "durationMs": 600 },
              { "name": "zoomIn", "description": "приближение", "durationMs": 700 } ]
            """);

        var animations = await _client.ListAnimationsAsync();

        Assert.Equal(2, animations.Count);
        Assert.Equal("fadeIn", animations[0].Name);
    }

    [Fact]
    public async Task CreateScenarioAsync_PostsJson()
    {
        RespondJson("""
            { "id": "11111111-1111-1111-1111-111111111111", "name": "демо",
              "description": "", "script": {}, "createdAtUtc": "2026-01-01T00:00:00Z",
              "updatedAtUtc": "2026-01-01T00:00:00Z" }
            """);

        var created = await _client.CreateScenarioAsync(new SaveScenarioRequest(
            "демо", null, new Dictionary<string, object?>()));

        Assert.Equal(HttpMethod.Post, _http.LastRequest!.Method);
        Assert.EndsWith("/api/scenarios", _http.LastRequest.RequestUri!.ToString());
        Assert.Equal("демо", created.Name);
    }

    [Fact]
    public async Task DeleteScenarioAsync_SendsDelete()
    {
        var id = Guid.NewGuid();

        await _client.DeleteScenarioAsync(id);

        Assert.Equal(HttpMethod.Delete, _http.LastRequest!.Method);
        Assert.EndsWith($"/api/scenarios/{id}", _http.LastRequest.RequestUri!.ToString());
    }

    [Fact]
    public async Task RenderAsync_WaitAppendsQuery()
    {
        RespondJson("""
            { "id": "22222222-2222-2222-2222-222222222222", "name": "v", "status": "Succeeded",
              "source": "Inline", "format": "mp4", "spec": null, "frameCount": 3, "output": null,
              "error": null, "createdAtUtc": "2026-01-01T00:00:00Z", "renderTimeMs": 100 }
            """);

        var job = await _client.RenderAsync(new RenderRequestDto
        {
            Script = new Dictionary<string, object?> { ["width"] = 64 },
        }, wait: true);

        Assert.Equal(HttpMethod.Post, _http.LastRequest!.Method);
        Assert.EndsWith("/api/videos?wait=true", _http.LastRequest.RequestUri!.ToString());
        Assert.True(job.IsSucceeded);
        Assert.Equal(3, job.FrameCount);
    }

    [Fact]
    public async Task ListJobsAsync_PassesStatusFilter()
    {
        RespondJson("[]");

        await _client.ListJobsAsync("succeeded");

        Assert.EndsWith("/api/videos?status=succeeded", _http.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task DownloadVideoAsync_ReturnsBytes()
    {
        _http.ResponseBytes = [1, 2, 3, 4];

        var bytes = await _client.DownloadVideoAsync(Guid.NewGuid());

        Assert.Equal([1, 2, 3, 4], bytes);
        Assert.EndsWith("/content", _http.LastRequest!.RequestUri!.ToString());
    }

    [Fact]
    public async Task RenderTemplateAsync_SendsMultipartWithAllParts()
    {
        RespondJson("""
            { "id": "33333333-3333-3333-3333-333333333333", "name": "t", "status": "Succeeded",
              "source": "Template", "format": "mp4", "spec": null, "frameCount": 75, "output": null,
              "error": null, "createdAtUtc": "2026-01-01T00:00:00Z", "renderTimeMs": 1000 }
            """);

        var job = await _client.RenderTemplateAsync(new TemplateRenderRequestDto
        {
            TemplateHtml = "<html>{{title}}</html>",
            DataJson = """{"title":"Тест"}""",
            Settings = new TemplateSettingsDto { Width = 64, Height = 64, Fps = 25 },
            Name = "шаблон-тест",
            Audio = ([1, 2, 3], "jingle.mp3"),
        }, wait: true);

        // Метод и путь + wait.
        Assert.Equal(HttpMethod.Post, _http.LastRequest!.Method);
        Assert.EndsWith("/api/template-videos?wait=true", _http.LastRequest.RequestUri!.ToString());

        // Multipart-заголовок.
        Assert.StartsWith("multipart/form-data", _http.LastMultipartContentType);

        // Все части присутствуют: шаблон, данные, настройки, имя, аудио.
        var body = System.Text.Encoding.UTF8.GetString(
            _http.LastMultipartBody!.Where(b => b >= 9 || b == 10 || b == 13).ToArray());
        Assert.Contains("template", body);
        Assert.Contains("text/html", body);
        Assert.Contains("<html>", body);
        Assert.Contains("name=data", body);
        Assert.Contains("Тест", body);
        Assert.Contains("name=settings", body);
        Assert.Contains("width", body);
        Assert.Contains("name=audio", body);
        Assert.Contains("jingle.mp3", body);
        Assert.Contains("name=name", body);
        Assert.Contains("шаблон-тест", body);

        Assert.Equal("Template", job.Source);
    }

    [Fact]
    public async Task RenderTemplateAsync_MinimalRequest_TemplateOnly()
    {
        RespondJson("""
            { "id": "44444444-4444-4444-4444-444444444444", "name": "m", "status": "Queued",
              "source": "Template", "format": "mp4", "spec": null, "frameCount": null, "output": null,
              "error": null, "createdAtUtc": "2026-01-01T00:00:00Z", "renderTimeMs": null }
            """);

        var job = await _client.RenderTemplateAsync(new TemplateRenderRequestDto { TemplateHtml = "<html></html>" });

        Assert.EndsWith("/api/template-videos", _http.LastRequest!.RequestUri!.ToString());
        var body = System.Text.Encoding.UTF8.GetString(_http.LastMultipartBody!);
        Assert.DoesNotContain("name=audio", body);
        Assert.DoesNotContain("name=settings", body);
        Assert.Equal("Queued", job.Status);
    }

    [Fact]
    public async Task RenderTemplatePreviewAsync_SendsTimeField()
    {
        _http.ResponseBytes = [9, 9, 9];

        var png = await _client.RenderTemplatePreviewAsync(
            new TemplateRenderRequestDto { TemplateHtml = "<html></html>" },
            t: 1.5);

        Assert.Equal([9, 9, 9], png);
        Assert.EndsWith("/api/template-videos/preview", _http.LastRequest!.RequestUri!.ToString());
        var body = System.Text.Encoding.UTF8.GetString(_http.LastMultipartBody!);
        Assert.Contains("name=t", body);
        Assert.Contains("1.5", body);
    }

    [Fact]
    public async Task Errors_ValidationProblem_ThrowsWithErrors()
    {
        _http.StatusCode = HttpStatusCode.BadRequest;
        RespondJson("""
            { "status": 400, "title": "Ошибка валидации",
              "errors": ["width должен быть чётным", "scenes[0]: start обязателен"] }
            """);

        var ex = await Assert.ThrowsAsync<CssVideoApiException>(() =>
            _client.RenderAsync(new RenderRequestDto()));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(2, ex.Errors.Count);
        Assert.Contains("чётным", ex.Errors[0]);
    }

    [Fact]
    public async Task Errors_NotFound_ThrowsWithDetail()
    {
        _http.StatusCode = HttpStatusCode.NotFound;
        RespondJson("""
            { "status": 404, "title": "Не найдено",
              "detail": "Задача рендеринга 00000000-0000-0000-0000-000000000000 не найдена." }
            """);

        var ex = await Assert.ThrowsAsync<CssVideoApiException>(() =>
            _client.GetJobAsync(Guid.NewGuid()));

        Assert.Equal(404, ex.StatusCode);
        Assert.Contains("не найдена", ex.Message);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace CssVideoApi.Api.Tests;

public class TemplateEndpointsTests(CssVideoApiFactory factory) : IClassFixture<CssVideoApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private const string TemplateHtml = """
        <!DOCTYPE html>
        <html>
        <head><style>
          body { margin: 0; background: #222; color: #fff; font-family: sans-serif; }
          .title { font-size: 24px; animation: reveal 1s ease forwards; opacity: 0; }
          @keyframes reveal { to { opacity: 1 } }
        </style></head>
        <body><div class="title">{{title}}</div></body>
        </html>
        """;

    private MultipartFormDataContent RenderForm(
        string template = TemplateHtml,
        string data = """{"title":"Тестовый шаблон"}""",
        string settings = """{"width":64,"height":64,"fps":10,"duration":1}""",
        byte[]? audio = null,
        string? audioName = "jingle.wav")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(template), "template", "template.html" },
        };

        if (data is not null)
        {
            form.Add(new StringContent(data), "data");
        }

        if (settings is not null)
        {
            form.Add(new StringContent(settings), "settings");
        }

        if (audio is not null)
        {
            form.Add(new ByteArrayContent(audio), "audio", audioName);
        }

        return form;
    }

    [Fact]
    public async Task Render_TemplateWithAudio_WaitsAndReturnsDownloadableVideo()
    {
        // settings.duration НЕ задаём — длительность должна взяться из звука (2.5 c у фейкового ffprobe).
        using var form = RenderForm(settings: """{"width":64,"height":64,"fps":10}""", audio: "fake-audio"u8.ToArray());
        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

        Assert.Equal("Succeeded", job.GetProperty("status").GetString());
        Assert.Equal("Template", job.GetProperty("source").GetString());
        Assert.Equal("mp4", job.GetProperty("format").GetString());

        // Звук определяет длительность: фейковый ffprobe говорит 2.5 c →
        // settings.duration переопределён на 2.5 с (без звука задали 1).
        Assert.Equal(2.5, job.GetProperty("spec").GetProperty("duration").GetDouble());
        Assert.Equal(25, job.GetProperty("frameCount").GetInt32()); // 2.5 c × 10 fps

        var download = await _client.GetAsync($"/api/videos/{id}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        var bytes = await download.Content.ReadAsByteArrayAsync();

        // Фейковый кодировщик помечает звуковой вариант маркером.
        var marker = "AUDIO+"u8.ToArray();
        Assert.True(
            bytes.AsSpan(0, Math.Min(marker.Length, bytes.Length)).SequenceEqual(marker),
            "В файле нет аудио-маркера — звук не дошёл до кодировщика");
        AssertContainsSequence(bytes, "FAKE-VIDEO-CONTENT"u8.ToArray());
    }

    private static void AssertContainsSequence(byte[] actual, byte[] pattern)
    {
        var found = false;
        for (var i = 0; i <= actual.Length - pattern.Length && !found; i++)
        {
            found = actual.AsSpan(i, pattern.Length).SequenceEqual(pattern);
        }

        Assert.True(found, "Последовательность не найдена в файле");
    }
    [Fact]
    public async Task Render_ExplicitDuration_OverridesAudioLength()
    {
        using var form = RenderForm(
            settings: """{"width":64,"height":64,"fps":10,"duration":1}""",
            audio: "x"u8.ToArray());

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, job.GetProperty("spec").GetProperty("duration").GetDouble());
    }

    [Fact]
    public async Task Render_AsyncMode_Returns202AndCompletes()
    {
        using var form = RenderForm();
        var response = await _client.PostAsync("/api/template-videos", form);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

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
    }

    [Fact]
    public async Task Render_GifWithAudio_Returns400()
    {
        using var form = RenderForm(
            settings: """{"width":64,"height":64,"fps":10,"duration":1,"format":"gif"}""",
            audio: "x"u8.ToArray());

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("GIF"));
    }

    [Fact]
    public async Task Render_WithoutTemplate_Returns400()
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent("""{"width":64}"""), "settings" },
        };

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("template"));
    }

    [Fact]
    public async Task Render_BadDataJson_Returns400()
    {
        using var form = RenderForm(data: "{не-json");

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Render_UnsupportedAudioExtension_Returns400()
    {
        using var form = RenderForm(audio: "x"u8.ToArray(), audioName: "jingle.flac");

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("flac"));
    }

    [Fact]
    public async Task Render_BadSettingsJson_Returns400()
    {
        using var form = RenderForm(settings: "{не-json");

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("settings"));
    }

    [Fact]
    public async Task Render_OddWidth_Returns400()
    {
        using var form = RenderForm(settings: """{"width":63}""");

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("width"));
    }

    [Fact]
    public async Task Render_WebmFormat_EndsUpInJob()
    {
        using var form = RenderForm(
            settings: """{"width":64,"height":64,"fps":10,"duration":1,"format":"webm"}""");

        var response = await _client.PostAsync("/api/template-videos?wait=true", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("webm", job.GetProperty("format").GetString());
        Assert.Equal("video/webm", job.GetProperty("output").GetProperty("contentType").GetString());
    }

    [Fact]
    public async Task Render_SubstitutesDataInHtml()
    {
        using var form = RenderForm();
        await _client.PostAsync("/api/template-videos?wait=true", form);

        // Фейковый шаблонный рендерер получает финальный HTML с подстановкой.
        var html = factory.TemplateRenderer.LastHtml;
        Assert.NotNull(html);
        Assert.Contains("Тестовый шаблон", html);
        Assert.DoesNotContain("{{title}}", html);
        Assert.Contains("window.__data", html);
        Assert.Contains("window.__duration", html);
    }

    [Fact]
    public async Task Preview_ReturnsPng()
    {
        using var form = RenderForm();
        var response = await _client.PostAsync("/api/template-videos/preview", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(factory.TemplateRenderer.Frame, await response.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Preview_TimeBeyondDuration_Returns400()
    {
        using var form = RenderForm();
        form.Add(new StringContent("99"), "t");

        var response = await _client.PostAsync("/api/template-videos/preview", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(problem.GetProperty("errors").EnumerateArray(), e => e.GetString()!.Contains("t"));
    }

    [Fact]
    public async Task Preview_WithAudio_DurationFromAudio()
    {
        using var form = RenderForm(
            settings: """{"width":64,"height":64,"fps":10}""",
            audio: "x"u8.ToArray());
        form.Add(new StringContent("2.4"), "t");

        var response = await _client.PostAsync("/api/template-videos/preview", form);

        // Длительность 2.5 c (из фейкового ffprobe) → t=2.4 внутри диапазона.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Delete_RemovesTemplateJob()
    {
        using var form = RenderForm();
        var response = await _client.PostAsync("/api/template-videos?wait=true", form);
        var job = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = job.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/videos/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/videos/{id}")).StatusCode);
    }
}

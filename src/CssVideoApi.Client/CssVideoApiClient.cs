using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace CssVideoApi.Client;

/// <summary>
/// Типизированный клиент CSS Video API. Используется MAUI-приложением и доступен
/// любым .NET-клиентом:
///
///   var api = new CssVideoApiClient(new HttpClient { BaseAddress = new Uri("http://localhost:5178") });
///   var job = await api.RenderTemplateAsync(Templates.BankReport, wait: true);
///   await File.WriteAllBytesAsync("report.mp4", await api.DownloadVideoAsync(job.Id));
///
/// HttpClient задаётся снаружи — можно настраивать таймауты, ретраи и BaseAddress.
/// </summary>
public sealed class CssVideoApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http = http ?? throw new ArgumentNullException(nameof(http));

    // ---- Health / Stats / Animations ----

    /// <summary>GET /api/health</summary>
    public async Task<HealthReportDto> GetHealthAsync(CancellationToken ct = default) =>
        await GetAsync<HealthReportDto>("api/health", ct);

    /// <summary>GET /api/stats</summary>
    public async Task<StatsDto> GetStatsAsync(CancellationToken ct = default) =>
        await GetAsync<StatsDto>("api/stats", ct);

    /// <summary>GET /api/animations</summary>
    public async Task<IReadOnlyList<AnimationDto>> ListAnimationsAsync(CancellationToken ct = default) =>
        await GetAsync<IReadOnlyList<AnimationDto>>("api/animations", ct);

    /// <summary>GET /api/animations/{name}</summary>
    public async Task<AnimationDto> GetAnimationAsync(string name, CancellationToken ct = default) =>
        await GetAsync<AnimationDto>($"api/animations/{Uri.EscapeDataString(name)}", ct);

    // ---- Scenarios ----

    /// <summary>GET /api/scenarios</summary>
    public async Task<IReadOnlyList<ScenarioDto>> ListScenariosAsync(CancellationToken ct = default) =>
        await GetAsync<IReadOnlyList<ScenarioDto>>("api/scenarios", ct);

    /// <summary>GET /api/scenarios/{id}</summary>
    public async Task<ScenarioDto> GetScenarioAsync(Guid id, CancellationToken ct = default) =>
        await GetAsync<ScenarioDto>($"api/scenarios/{id}", ct);

    /// <summary>POST /api/scenarios</summary>
    public async Task<ScenarioDto> CreateScenarioAsync(SaveScenarioRequest request, CancellationToken ct = default)
    {
        using var response = await _http.PostAsJsonAsync("api/scenarios", request, Json, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<ScenarioDto>(Json, ct))!;
    }

    /// <summary>PUT /api/scenarios/{id}</summary>
    public async Task<ScenarioDto> UpdateScenarioAsync(Guid id, SaveScenarioRequest request, CancellationToken ct = default)
    {
        using var response = await _http.PutAsJsonAsync($"api/scenarios/{id}", request, Json, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<ScenarioDto>(Json, ct))!;
    }

    /// <summary>DELETE /api/scenarios/{id}</summary>
    public async Task DeleteScenarioAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await _http.DeleteAsync($"api/scenarios/{id}", ct);
        await EnsureSuccess(response, ct);
    }

    /// <summary>POST /api/scenarios/{id}/render[?wait=true] — рендер сохранённого сценария.</summary>
    public async Task<RenderJob> RenderScenarioAsync(
        Guid id,
        string? format = null,
        string? name = null,
        bool wait = false,
        CancellationToken ct = default)
    {
        using var body = new StringContent(
            JsonSerializer.Serialize(new { format, name }, Json),
            Encoding.UTF8,
            "application/json");
        using var response = await _http.PostAsync($"api/scenarios/{id}/render{(wait ? "?wait=true" : "")}", body, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<RenderJob>(Json, ct))!;
    }

    // ---- Videos ----

    /// <summary>POST /api/videos[?wait=true] — рендер inline-сценария (data.json).</summary>
    public async Task<RenderJob> RenderAsync(RenderRequestDto request, bool wait = false, CancellationToken ct = default)
    {
        using var response = await _http.PostAsJsonAsync($"api/videos{(wait ? "?wait=true" : "")}", request, Json, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<RenderJob>(Json, ct))!;
    }

    /// <summary>GET /api/videos?status= — список задач (свежие первыми).</summary>
    public async Task<IReadOnlyList<RenderJob>> ListJobsAsync(string? status = null, CancellationToken ct = default)
    {
        var query = string.IsNullOrWhiteSpace(status) ? "" : $"?status={Uri.EscapeDataString(status)}";
        return await GetAsync<IReadOnlyList<RenderJob>>($"api/videos{query}", ct);
    }

    /// <summary>GET /api/videos/{id} — статус задачи.</summary>
    public async Task<RenderJob> GetJobAsync(Guid id, CancellationToken ct = default) =>
        await GetAsync<RenderJob>($"api/videos/{id}", ct);

    /// <summary>GET /api/videos/{id}/content — готовое видео (mp4/webm/gif).</summary>
    public async Task<byte[]> DownloadVideoAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await _http.GetAsync($"api/videos/{id}/content", ct);
        await EnsureSuccess(response, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    /// <summary>DELETE /api/videos/{id} — удалить задачу и файл.</summary>
    public async Task DeleteJobAsync(Guid id, CancellationToken ct = default)
    {
        using var response = await _http.DeleteAsync($"api/videos/{id}", ct);
        await EnsureSuccess(response, ct);
    }

    // ---- Preview ----

    /// <summary>POST /api/preview — PNG-кадр сценария в момент t.</summary>
    public async Task<byte[]> RenderPreviewAsync(
        Dictionary<string, object?> script,
        double t = 0,
        CancellationToken ct = default)
    {
        using var response = await _http.PostAsJsonAsync("api/preview", new { script, t }, Json, ct);
        await EnsureSuccess(response, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    /// <summary>POST /api/preview — PNG-кадр сохранённого сценария в момент t.</summary>
    public async Task<byte[]> RenderPreviewAsync(Guid scenarioId, double t = 0, CancellationToken ct = default)
    {
        using var response = await _http.PostAsJsonAsync("api/preview", new { scenarioId, t }, Json, ct);
        await EnsureSuccess(response, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    // ---- Templates (HTML + данные + звук) ----

    /// <summary>POST /api/template-videos[?wait=true] — рендер HTML-шаблона с данными и звуком.</summary>
    public async Task<RenderJob> RenderTemplateAsync(TemplateRenderRequestDto request, bool wait = false, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var form = BuildTemplateForm(request);
        using var response = await _http.PostAsync($"api/template-videos{(wait ? "?wait=true" : "")}", form, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<RenderJob>(Json, ct))!;
    }

    /// <summary>POST /api/template-videos/preview — PNG-кадр шаблона в момент t.</summary>
    public async Task<byte[]> RenderTemplatePreviewAsync(TemplateRenderRequestDto request, double t = 0, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var form = BuildTemplateForm(request);
        form.Add(new StringContent(t.ToString(System.Globalization.CultureInfo.InvariantCulture)), "t");
        using var response = await _http.PostAsync("api/template-videos/preview", form, ct);
        await EnsureSuccess(response, ct);
        return await response.Content.ReadAsByteArrayAsync(ct);
    }

    private static MultipartFormDataContent BuildTemplateForm(TemplateRenderRequestDto request)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(request.TemplateHtml, Encoding.UTF8, "text/html"), "template", "template.html" },
        };

        if (!string.IsNullOrWhiteSpace(request.DataJson))
        {
            form.Add(new StringContent(request.DataJson, Encoding.UTF8, "application/json"), "data");
        }

        if (request.Settings is not null)
        {
            form.Add(new StringContent(JsonSerializer.Serialize(request.Settings, Json), Encoding.UTF8, "application/json"), "settings");
        }

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            form.Add(new StringContent(request.Name), "name");
        }

        if (request.Audio is { } audio)
        {
            form.Add(new ByteArrayContent(audio.Content), "audio", audio.FileName);
        }

        return form;
    }

    // ---- Общие ----

    private async Task<T> GetAsync<T>(string uri, CancellationToken ct)
    {
        using var response = await _http.GetAsync(uri, ct);
        await EnsureSuccess(response, ct);
        return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
    }

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = $"{(int)response.StatusCode} {response.StatusCode}";
        List<string>? errors = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("errors", out var errorsElement))
                {
                    errors = errorsElement.ValueKind == JsonValueKind.Array
                        ? errorsElement.EnumerateArray().Select(e => e.GetString() ?? "").ToList()
                        : null;
                }

                if (document.RootElement.TryGetProperty("detail", out var detail))
                {
                    message += $": {detail.GetString()}";
                }
            }
        }
        catch (JsonException)
        {
            // тело не JSON — оставляем чистый статус
        }

        throw new CssVideoApiException((int)response.StatusCode, message, errors);
    }
}

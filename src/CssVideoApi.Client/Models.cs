using System.Text.Json.Serialization;

namespace CssVideoApi.Client;

/// <summary>Задача рендеринга (ответ /api/videos*).</summary>
public sealed record RenderJob(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("scenarioId")] Guid? ScenarioId,
    [property: JsonPropertyName("format")] string Format,
    [property: JsonPropertyName("spec")] RenderSpecDto? Spec,
    [property: JsonPropertyName("frameCount")] int? FrameCount,
    [property: JsonPropertyName("output")] JobOutputDto? Output,
    [property: JsonPropertyName("error")] string? Error,
    [property: JsonPropertyName("createdAtUtc")] DateTimeOffset CreatedAtUtc,
    [property: JsonPropertyName("renderTimeMs")] double? RenderTimeMs)
{
    public bool IsSucceeded => string.Equals(Status, "Succeeded", StringComparison.Ordinal);

    public bool IsFailed => string.Equals(Status, "Failed", StringComparison.Ordinal);

    public bool IsTerminal => IsSucceeded || IsFailed;
}

public sealed record RenderSpecDto(
    [property: JsonPropertyName("width")] int Width,
    [property: JsonPropertyName("height")] int Height,
    [property: JsonPropertyName("fps")] int Fps,
    [property: JsonPropertyName("duration")] double Duration);

public sealed record JobOutputDto(
    [property: JsonPropertyName("fileName")] string FileName,
    [property: JsonPropertyName("sizeBytes")] long SizeBytes,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("downloadUrl")] string DownloadUrl);

/// <summary>Сохранённый сценарий (/api/scenarios).</summary>
public sealed record ScenarioDto(
    [property: JsonPropertyName("id")] Guid Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("script")] Dictionary<string, object?>? Script,
    [property: JsonPropertyName("createdAtUtc")] DateTimeOffset CreatedAtUtc,
    [property: JsonPropertyName("updatedAtUtc")] DateTimeOffset UpdatedAtUtc);

/// <summary>Запрос создания/обновления сценария.</summary>
public sealed record SaveScenarioRequest(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("script")] Dictionary<string, object?> Script);

/// <summary>Анимация каталога (/api/animations).</summary>
public sealed record AnimationDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("durationMs")] int DurationMs);

/// <summary>Статистика (/api/stats).</summary>
public sealed record StatsDto(
    [property: JsonPropertyName("totalJobs")] int TotalJobs,
    [property: JsonPropertyName("jobsByStatus")] Dictionary<string, int>? JobsByStatus,
    [property: JsonPropertyName("scenariosStored")] int ScenariosStored,
    [property: JsonPropertyName("framesRendered")] long FramesRendered,
    [property: JsonPropertyName("bytesProduced")] long BytesProduced,
    [property: JsonPropertyName("queueDepth")] int QueueDepth,
    [property: JsonPropertyName("uptimeSeconds")] double UptimeSeconds);

public sealed record HealthComponentDto(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("ok")] bool Ok,
    [property: JsonPropertyName("detail")] string Detail);

/// <summary>Здоровье (/api/health).</summary>
public sealed record HealthReportDto(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("uptimeSeconds")] double UptimeSeconds,
    [property: JsonPropertyName("checks")] IReadOnlyList<HealthComponentDto>? Checks);

/// <summary>
/// Запрос рендера inline-сценария или сценария по id (POST /api/videos).
/// Script — data.json-подобный объект: width/height/fps/duration/scenes.
/// </summary>
public sealed record RenderRequestDto
{
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("format")]
    public string? Format { get; init; }

    [JsonPropertyName("scenarioId")]
    public Guid? ScenarioId { get; init; }

    [JsonPropertyName("script")]
    public Dictionary<string, object?>? Script { get; init; }
}

/// <summary>Настройки рендера шаблона (multipart-часть settings).</summary>
public sealed record TemplateSettingsDto
{
    [JsonPropertyName("width")]
    public int? Width { get; init; }

    [JsonPropertyName("height")]
    public int? Height { get; init; }

    [JsonPropertyName("fps")]
    public int? Fps { get; init; }

    [JsonPropertyName("duration")]
    public double? Duration { get; init; }

    [JsonPropertyName("format")]
    public string? Format { get; init; }
}

/// <summary>Рендер HTML-шаблона: шаблон, данные, настройки и (опционально) звук.</summary>
public sealed record TemplateRenderRequestDto
{
    public required string TemplateHtml { get; init; }

    /// <summary>JSON-объект с данными подстановки ({{ключ.путь}}), или null.</summary>
    public string? DataJson { get; init; }

    public TemplateSettingsDto? Settings { get; init; }

    /// <summary>Имя задачи.</summary>
    public string? Name { get; init; }

    /// <summary>Звук: WAV/MP3 байты + имя файла, или null.</summary>
    public (byte[] Content, string FileName)? Audio { get; init; }
}

/// <summary>Ошибка API: статус HTTP + ошибки валидации из ProblemDetails.</summary>
public sealed class CssVideoApiException : Exception
{
    public CssVideoApiException(int statusCode, string message, IReadOnlyList<string>? errors = null)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors ?? [];
    }

    public int StatusCode { get; }

    public IReadOnlyList<string> Errors { get; }
}

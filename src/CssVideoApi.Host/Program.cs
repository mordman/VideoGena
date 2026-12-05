using System.Text.Json.Serialization;
using CssVideoApi.Application;
using CssVideoApi.Application.Services;
using CssVideoApi.Host;
using CssVideoApi.Infrastructure;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

// MVC + строгий JSON: неизвестные поля запроса → 400 (опечатки не игнорируются молча).
builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    });

// Clean Architecture: Application (сервисы, валидация, конвейер) + Infrastructure (Playwright, ffmpeg, очередь).
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Единая точка обработки ошибок → ProblemDetails.
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

// CORS для браузерных клиентов и демо-страниц.
builder.Services.AddCors(options => options.AddPolicy(
    "demo",
    policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

// Swagger / OpenAPI.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "CSS Video API",
        Version = "v1",
        Description =
            "Рендер видео из CSS-анимаций по серверной схеме «HTML-сцена → детерминированные кадры " +
            "(headless Chromium + Web Animations API) → ffmpeg». " +
            "Сценарий — JSON-таймлайн (data.json) из руководства «Как сделать видео из CSS-анимации».",
    });
});

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "CSS Video API v1");
    });
}

app.UseCors("demo");
app.MapControllers();

// Демо-сценарий из руководства — чтобы API был полезен сразу после запуска.
if (app.Configuration.GetValue("SeedDemoScenario", true))
{
    await app.Services.GetRequiredService<ScenarioService>().SeedDemoScenarioAsync();
}

app.Run();

/// <summary>Маркер для WebApplicationFactory в интеграционных тестах.</summary>
public partial class Program;

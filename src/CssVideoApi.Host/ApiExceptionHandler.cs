using CssVideoApi.Application.Exceptions;
using CssVideoApi.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CssVideoApi.Host;

/// <summary>
/// Единый обработчик ошибок: доменные и прикладные исключения → ProblemDetails
/// с корректным HTTP-статусом и списком ошибок валидации.
/// </summary>
public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        (int StatusCode, string Title, string? Detail, IReadOnlyList<string>? Errors) result = exception switch
        {
            ValidationException validation => (
                StatusCodes.Status400BadRequest, "Ошибка валидации", null, (IReadOnlyList<string>?)validation.Errors),
            DomainException domain => (
                StatusCodes.Status400BadRequest, "Нарушение бизнес-правил", domain.Message, null),
            NotFoundException notFound => (
                StatusCodes.Status404NotFound, "Не найдено", notFound.Message, null),
            ConflictException conflict => (
                StatusCodes.Status409Conflict, "Конфликт состояния", conflict.Message, null),
            QueueFullException queueFull => (
                StatusCodes.Status503ServiceUnavailable, "Сервис перегружен", queueFull.Message, null),
            OperationCanceledException => (
                499, "Запрос отменён клиентом", null, null),
            _ => (
                StatusCodes.Status500InternalServerError, "Внутренняя ошибка сервера", null, null),
        };
        var (statusCode, title, detail, errors) = result;

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Необработанная ошибка {Method} {Path}", httpContext.Request.Method, httpContext.Request.Path);
        }
        else
        {
            logger.LogInformation(
                "{Method} {Path} → {StatusCode}: {Message}",
                httpContext.Request.Method, httpContext.Request.Path, statusCode, exception.Message);
        }

        if (statusCode == 499)
        {
            // Клиент уже отключился — ответ писать некому.
            return true;
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path,
        };
        if (errors is { Count: > 0 })
        {
            problem.Extensions["errors"] = errors;
        }

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken);
        return true;
    }
}

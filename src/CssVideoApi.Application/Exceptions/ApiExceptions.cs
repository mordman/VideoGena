namespace CssVideoApi.Application.Exceptions;

/// <summary>HTTP 404.</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message)
        : base(message)
    {
    }
}

/// <summary>HTTP 409 — конфликт состояния (дубликат имени, видео ещё не готово).</summary>
public class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }
}

/// <summary>HTTP 400 — ошибки валидации запроса.</summary>
public class ValidationException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationException(IReadOnlyList<string> errors)
        : base("Запрос не прошёл валидацию.")
    {
        Errors = errors;
    }
}

/// <summary>HTTP 503 — очередь рендеринга заполнена.</summary>
public class QueueFullException : Exception
{
    public QueueFullException(string message)
        : base(message)
    {
    }
}

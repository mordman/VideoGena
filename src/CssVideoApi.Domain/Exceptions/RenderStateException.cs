namespace CssVideoApi.Domain.Exceptions;

/// <summary>
/// Попытка недопустимого перехода между статусами задачи рендеринга.
/// Маппится на HTTP 409 (Concurrency conflict).
/// </summary>
public class RenderStateException : DomainException
{
    public RenderStateException(string from, string to)
        : base($"Недопустимый переход статуса задачи рендеринга: {from} → {to}.")
    {
        From = from;
        To = to;
    }

    public string From { get; }

    public string To { get; }
}

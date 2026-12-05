namespace CssVideoApi.Domain.Exceptions;

/// <summary>
/// Базовое доменное исключение: нарушение инварианта или бизнес-правила.
/// Маппится на HTTP 400.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message)
        : base(message)
    {
    }
}

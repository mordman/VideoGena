namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Абстракция системного времени — тестируемость без ожиданий.
/// </summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

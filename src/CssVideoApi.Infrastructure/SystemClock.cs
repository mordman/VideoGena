using CssVideoApi.Application.Abstractions;

namespace CssVideoApi.Infrastructure;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

namespace CssVideoApi.Domain.ValueObjects;

/// <summary>
/// Статус задачи рендеринга. Допустимые переходы:
/// Queued → Rendering → Encoding → Succeeded, либо любой активный статус → Failed.
/// </summary>
public enum RenderStatus
{
    Queued,
    Rendering,
    Encoding,
    Succeeded,
    Failed,
}

public static class RenderStatusExtensions
{
    public static bool IsTerminal(this RenderStatus status) =>
        status is RenderStatus.Succeeded or RenderStatus.Failed;
}

/// <summary>Откуда взялся сценарий для задачи рендеринга.</summary>
public enum RenderSource
{
    /// <summary>Сценарий передан прямо в запросе (inline data.json).</summary>
    Inline,

    /// <summary>Сценарий сохранён в библиотеке и отрендерен по ссылке.</summary>
    Scenario,

    /// <summary>HTML+CSS+JS-шаблон с данными подстановки (и опциональным звуком).</summary>
    Template,
}

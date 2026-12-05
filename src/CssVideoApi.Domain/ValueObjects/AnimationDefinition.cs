namespace CssVideoApi.Domain.ValueObjects;

/// <summary>
/// Описание CSS-анимации из каталога. Сам CSS живёт в Infrastructure
/// (StageHtmlBuilder); домен знает только имя, длительность и описание.
/// </summary>
/// <param name="Name">Имя анимации, как в сценарии ("fadeIn" и т.п.).</param>
/// <param name="Description">Краткое описание эффекта для каталога /api/animations.</param>
/// <param name="DurationMs">Длительность CSS-анимации, мс.</param>
public sealed record AnimationDefinition(string Name, string Description, int DurationMs);

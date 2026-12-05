using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Abstractions;

/// <summary>
/// Подготовка HTML-шаблона к рендеру: подстановка {{ключ.путь}} значениями из JSON-данных
/// и инъекция window.__data / window.__duration для JS шаблона.
/// </summary>
public interface ITemplateComposer
{
    /// <param name="templateHtml">Шаблон с плейсхолдерами.</param>
    /// <param name="dataJson">JSON-объект с данными (или null).</param>
    /// <param name="spec">Спецификация видео: длительность попадает в window.__duration.</param>
    string Compose(string templateHtml, string? dataJson, RenderSpec spec);
}

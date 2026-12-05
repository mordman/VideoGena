using System.Globalization;
using System.Text;
using System.Text.Json;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Infrastructure.Rendering;

/// <summary>
/// Подготовка HTML-шаблона к рендеру:
/// 1) подстановка {{ключ.путь}} значениями из JSON-данных (числа, строки, bool;
///    массивы/объекты вставляются как JSON);
/// 2) инъекция window.__data (данные) и window.__duration (длительность, с)
///    перед </head>, либо в начало документа.
/// </summary>
public sealed class TemplateComposer : ITemplateComposer
{
    public string Compose(string templateHtml, string? dataJson, RenderSpec spec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(templateHtml);
        ArgumentNullException.ThrowIfNull(spec);

        var html = templateHtml;

        if (!string.IsNullOrWhiteSpace(dataJson))
        {
            foreach (var (path, value) in Flatten(dataJson))
            {
                html = html.Replace("{{" + path + "}}", value, StringComparison.Ordinal);
            }
        }

        var injection = BuildInjection(dataJson, spec);
        html = html.Contains("</head>", StringComparison.OrdinalIgnoreCase)
            ? ReplaceFirst(html, "</head>", injection + "</head>")
            : injection + html;

        return html;
    }

    /// <summary>Инъекция __data/__duration как JSON-безопасного скрипта.</summary>
    private static string BuildInjection(string? dataJson, RenderSpec spec)
    {
        var duration = spec.DurationSeconds.ToString("0.###############", CultureInfo.InvariantCulture);
        var data = string.IsNullOrWhiteSpace(dataJson)
            ? "{}"
            : EscapeForInlineScript(dataJson);

        return "<script>window.__data = " + data + "; window.__duration = " + duration + ";</script>";
    }

    /// <summary>
    /// Экранирует символы, ломающие inline-скрипт: &lt;/script&gt; внутри JSON-строк
    /// заменяется на \\u003C (JSON-эскейп не меняет значение), U+2028/2029 — аналогично.
    /// </summary>
    private static string EscapeForInlineScript(string json) => json
        .Replace("<", "\\u003C", StringComparison.Ordinal)
        .Replace(">", "\\u003E", StringComparison.Ordinal)
        .Replace("\u2028", "\\u2028", StringComparison.Ordinal)
        .Replace("\u2029", "\\u2029", StringComparison.Ordinal);

    /// <summary>Плоский словарь «путь → значение» для подстановки: a.b.0.c → значение.</summary>
    internal static IReadOnlyList<(string Path, string Value)> Flatten(string dataJson)
    {
        using var document = JsonDocument.Parse(dataJson);
        var result = new List<(string, string)>();
        FlattenInto(document.RootElement, string.Empty, result);
        return result;
    }

    private static void FlattenInto(JsonElement element, string prefix, List<(string, string)> result)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    var path = prefix.Length == 0 ? property.Name : prefix + "." + property.Name;
                    FlattenInto(property.Value, path, result);
                }

                break;

            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    FlattenInto(item, $"{prefix}.{index}", result);
                    index++;
                }

                break;

            case JsonValueKind.String:
                result.Add((prefix, element.GetString() ?? string.Empty));
                break;

            case JsonValueKind.Number:
                result.Add((prefix, element.GetRawText()));
                break;

            case JsonValueKind.True:
            case JsonValueKind.False:
                result.Add((prefix, element.GetRawText()));
                break;

            case JsonValueKind.Null:
            default:
                result.Add((prefix, string.Empty));
                break;
        }
    }

    private static string ReplaceFirst(string text, string search, string replace)
    {
        var index = text.IndexOf(search, StringComparison.OrdinalIgnoreCase);
        return index < 0 ? text : string.Concat(text.AsSpan(0, index), replace, text.AsSpan(index + search.Length));
    }
}

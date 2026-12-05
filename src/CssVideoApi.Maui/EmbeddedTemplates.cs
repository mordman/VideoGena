using System.Reflection;

namespace CssVideoApi.Maui;

/// <summary>
/// Шаблоны-примеры (samples/templates) зашиты в сборку как EmbeddedResource:
/// bank-report, new-year, shampoo, intro-minimal + демо-звук jingle.mp3.
/// </summary>
internal static class EmbeddedTemplates
{
    public const string BankReport = "bank-report";
    public const string NewYear = "new-year";
    public const string Shampoo = "shampoo";
    public const string IntroMinimal = "intro-minimal";

    public static IReadOnlyList<string> All { get; } =
    [
        BankReport,
        NewYear,
        Shampoo,
        IntroMinimal,
    ];

    public static string ReadHtml(string templateName) =>
        ReadText($"Templates.{templateName}.html");

    /// <summary>JSON с данными подстановки шаблона или null.</summary>
    public static string? TryReadData(string templateName)
    {
        try
        {
            return ReadText($"Templates.{templateName}.data.json");
        }
        catch (System.Resources.MissingManifestResourceException)
        {
            return null;
        }
    }

    /// <summary>Демо-звук (3 с, mp3) или null, если не зашит.</summary>
    public static byte[]? TryReadAudio()
    {
        try
        {
            var assembly = typeof(EmbeddedTemplates).GetTypeInfo().Assembly;
            using var stream = assembly.GetManifestResourceStream("Templates.jingle.mp3");
            if (stream is null)
            {
                return null;
            }

            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string ReadText(string resourceName)
    {
        var assembly = typeof(EmbeddedTemplates).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new System.Resources.MissingManifestResourceException($"Ресурс {resourceName} не найден.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

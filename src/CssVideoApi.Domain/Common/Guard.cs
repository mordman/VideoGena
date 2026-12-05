using System.Text.RegularExpressions;

namespace CssVideoApi.Domain.Common;

/// <summary>
/// Простые проверки аргументов доменных типов.
/// </summary>
public static partial class Guard
{
    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{6})$", RegexOptions.CultureInvariant)]
    private static partial Regex HexColorRegex();

    public static string NotNullOrWhiteSpace(string? value, string paramName, string error)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException(error, paramName);
        }

        return value;
    }

    public static string ColorOrNull(string? value, string paramName)
    {
        if (value is null)
        {
            return null!;
        }

        if (!HexColorRegex().IsMatch(value))
        {
            throw new ArgumentException(
                $"'{value}' не является цветом; ожидается hex-формат #RGB или #RRGGBB.", paramName);
        }

        return value;
    }

    public static bool IsValidHexColor(string? value) =>
        value is null || HexColorRegex().IsMatch(value);
}

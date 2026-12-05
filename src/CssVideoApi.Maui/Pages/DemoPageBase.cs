using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using CssVideoApi.Client;

namespace CssVideoApi.Maui;

/// <summary>Каркас страницы демо: описание, кнопки, индикатор, статус, результат.</summary>
public abstract class DemoPageBase : ContentPage
{
    protected readonly ActivityIndicator Busy = new() { IsRunning = false, HorizontalOptions = LayoutOptions.Start };
    protected readonly Label Status = new() { FontSize = 13, TextColor = Colors.Black, IsVisible = false };
    protected readonly Label ResultJson = new()
    {
        FontSize = 12,
        FontFamily = "monospace",
        TextType = TextType.Text,
        LineBreakMode = LineBreakMode.CharacterWrap,
    };

    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    protected static Label Description(string text) => new()
    {
        Text = text,
        StyleId = "description",
        FontSize = 13,
        TextColor = Color.FromArgb("#475569"),
        LineBreakMode = LineBreakMode.WordWrap,
    };

    protected static Button Primary(string text) => new()
    {
        Text = text,
        StyleId = "primary",
        BackgroundColor = Color.FromArgb("#38bdf8"),
        TextColor = Color.FromArgb("#0b1220"),
        CornerRadius = 8,
        Padding = new Thickness(14, 10),
        FontAttributes = FontAttributes.Bold,
    };

    protected void ShowResult(object? value)
    {
        Status.IsVisible = false;
        ResultJson.Text = value switch
        {
            null => string.Empty,
            string text => text,
            JsonElement element => JsonSerializer.Serialize(element, PrettyJson),
            _ => JsonSerializer.Serialize(value, PrettyJson),
        };
        ResultJson.IsVisible = true;
    }

    protected void ShowError(Exception ex)
    {
        ResultJson.IsVisible = false;
        Status.TextColor = Color.FromArgb("#dc2626");
        Status.Text = ex switch
        {
            CssVideoApiException api when api.Errors.Count > 0 =>
                $"{api.StatusCode}: {string.Join("\n", api.Errors)}",
            CssVideoApiException api => $"{api.StatusCode} {api.Message}",
            HttpRequestException => $"Сервер недоступен по {ApiSettings.BaseUrl}. " +
                                    "Запустите API (dotnet run --project src/CssVideoApi.Host) и проверьте URL.",
            _ => ex.Message,
        };
        Status.IsVisible = true;
    }

    protected async Task RunAsync(Func<Task> action)
    {
        Busy.IsRunning = true;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
        finally
        {
            Busy.IsRunning = false;
        }
    }

    /// <summary>Сохраняет байты в AppData и открывает системным плеером.</summary>
    protected static async Task OpenWithPlayerAsync(byte[] content, string fileName)
    {
        var path = Path.Combine(FileSystem.AppDataDirectory, fileName);
        await File.WriteAllBytesAsync(path, content);
        await Launcher.OpenAsync(new OpenFileRequest { File = new ReadOnlyFile(path) });
    }

    /// <summary>Сохраняет байты и отдаёт путь — например, для Image.Source.</summary>
    protected static async Task<string> SaveToAppDataAsync(byte[] content, string fileName)
    {
        var path = Path.Combine(FileSystem.AppDataDirectory, fileName);
        await File.WriteAllBytesAsync(path, content);
        return path;
    }
}

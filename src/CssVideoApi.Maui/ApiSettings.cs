using CssVideoApi.Client;

namespace CssVideoApi.Maui;

/// <summary>
/// Базовый URL API (сохраняется в Preferences) + фабрика клиента.
/// Для Android-эмулятора по умолчанию подставляется 10.0.2.2 (localhost хоста).
/// </summary>
internal static class ApiSettings
{
    private const string Key = "apiBaseUrl";

    private static readonly string Default =
        DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:5178"
            : "http://localhost:5178";

    public static string BaseUrl
    {
        get => Preferences.Get(Key, Default);
        set => Preferences.Set(Key, value.TrimEnd('/'));
    }

    public static CssVideoApiClient CreateClient() => new(new HttpClient
    {
        BaseAddress = new Uri(BaseUrl),
        Timeout = TimeSpan.FromMinutes(10),
    });
}

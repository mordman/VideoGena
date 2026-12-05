using Microsoft.UI.Xaml;

namespace CssVideoApi.Maui.WinUI;

/// <summary>
/// Точка входа Windows (WinUI): Main генерируется из этого XAML,
/// приложение MAUI создаётся в MauiProgram.
/// </summary>
public sealed partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

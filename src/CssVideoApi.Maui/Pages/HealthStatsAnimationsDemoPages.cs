namespace CssVideoApi.Maui;

/// <summary>Демо GET /api/health: состояние компонентов сервиса.</summary>
public sealed class HealthDemoPage : DemoPageBase
{
    public HealthDemoPage()
    {
        Title = "GET /api/health";

        var button = Primary("Выполнить");
        button.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var report = await ApiSettings.CreateClient().GetHealthAsync();
            ShowResult(report);
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "GET /api/health", StyleId = "DemoTitle", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "Возвращает 200, если сервис работоспособен, и состояние трёх компонентов: " +
                        "renderer — headless Chromium запускается, encoder — ffmpeg доступен, " +
                        "storage — каталог видео доступен на запись. 503 означает неработоспособное хранилище."),
                    button,
                    Busy,
                    Status,
                    ResultJson,
                },
            },
        };
    }
}

/// <summary>Демо GET /api/stats: счётчики сервиса.</summary>
public sealed class StatsDemoPage : DemoPageBase
{
    public StatsDemoPage()
    {
        Title = "GET /api/stats";

        var button = Primary("Выполнить");
        button.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var stats = await ApiSettings.CreateClient().GetStatsAsync();
            ShowResult(stats);
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "GET /api/stats", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "Счётчики: всего задач и по статусам (Queued/Rendering/Encoding/Succeeded/Failed), " +
                        "отрендерено кадров, произведено байтов, сохранённых сценариев, глубина очереди, uptime. " +
                        "Понятно для мониторинга; данные in-memory — после рестарта сервиса обнуляются."),
                    button,
                    Busy,
                    Status,
                    ResultJson,
                },
            },
        };
    }
}

/// <summary>Демо GET /api/animations и GET /api/animations/{name}.</summary>
public sealed class AnimationsDemoPage : DemoPageBase
{
    public AnimationsDemoPage()
    {
        Title = "GET /api/animations";

        var layout = new VerticalStackLayout { Padding = 16, Spacing = 12 };

        var listButton = Primary("Список анимаций");
        var detailButton = Primary("Детали zoomIn");

        listButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var animations = await ApiSettings.CreateClient().ListAnimationsAsync();
            ShowResult(animations);
        });

        detailButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var animation = await ApiSettings.CreateClient().GetAnimationAsync("zoomIn");
            ShowResult(animation);
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Каталог анимаций", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "11 CSS-анимаций для сценариев: fadeIn, fadeOut, slideIn, slideInRight, slideUp, slideDown, " +
                        "zoomIn, zoomOut, bounceIn, flipIn, blurIn. Имя анимации указывается в scenes[].animation. " +
                        "Первая кнопка — весь каталог, вторая — один элемент по имени (404, если имени нет)."),
                    listButton,
                    detailButton,
                    Busy,
                    Status,
                    ResultJson,
                },
            },
        };
    }
}

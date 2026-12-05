namespace CssVideoApi.Maui;

/// <summary>Главная страница: адрес сервера + список демо по всем endpoint'ам API.</summary>
public sealed class MainPage : ContentPage
{
    public MainPage()
    {
        Title = "CSS Video API — демо";

        var urlEntry = new Entry
        {
            Text = ApiSettings.BaseUrl,
            Keyboard = Keyboard.Url,
            Placeholder = "http://localhost:5178",
        };
        urlEntry.Completed += (_, _) => SaveUrl(urlEntry.Text);
        urlEntry.Unfocused += (_, _) => SaveUrl(urlEntry.Text);

        DemoItem[] demos =
        [
            new("1. Health — состояние сервиса",
                "GET /api/health: renderer (Chromium), encoder (ffmpeg), storage, uptime",
                () => new HealthDemoPage()),
            new("2. Stats — статистика",
                "GET /api/stats: задачи по статусам, кадры, байты, глубина очереди, uptime",
                () => new StatsDemoPage()),
            new("3. Animations — каталог анимаций",
                "GET /api/animations и GET /api/animations/{name} — 11 CSS-анимаций",
                () => new AnimationsDemoPage()),
            new("4. Scenarios — библиотека сценариев",
                "GET/POST /api/scenarios, PUT/DELETE /{id}, POST /{id}/render?wait=true",
                () => new ScenariosDemoPage()),
            new("5. Видео из data.json (inline)",
                "POST /api/videos?wait=true — «Привет → Как дела → Пока» из руководства",
                () => new InlineVideoDemoPage()),
            new("6. Превью-кадр (PNG)",
                "POST /api/preview — кадр любого момента без рендера всего ролика",
                () => new PreviewDemoPage()),
            new("7. Задачи рендеринга",
                "GET /api/videos?status=…, GET /{id}, GET /{id}/content, DELETE /{id}",
                () => new JobsDemoPage()),
            new("8. HTML-шаблоны + звук + данные",
                "POST /api/template-videos (multipart) и /preview: bank-report, new-year, шампунь, jingle.mp3",
                () => new TemplatesDemoPage()),
        ];

        var list = new ListView(ListViewCachingStrategy.RecycleElement)
        {
            ItemsSource = demos,
            HasUnevenRows = true,
            ItemTemplate = new DataTemplate(() =>
            {
                var title = new Label { FontSize = 16, FontAttributes = FontAttributes.Bold };
                title.SetBinding(Label.TextProperty, nameof(DemoItem.Title));

                var subtitle = new Label
                {
                    FontSize = 12,
                    TextColor = Color.FromArgb("#64748b"),
                    LineBreakMode = LineBreakMode.WordWrap,
                };
                subtitle.SetBinding(Label.TextProperty, nameof(DemoItem.Subtitle));

                return new ViewCell
                {
                    View = new StackLayout
                    {
                        Padding = 10,
                        Spacing = 3,
                        Children = { title, subtitle },
                    },
                };
            }),
        };

        list.ItemSelected += async (_, eventArgs) =>
        {
            if (eventArgs.SelectedItem is DemoItem item)
            {
                list.SelectedItem = null;
                await Navigation.PushAsync(item.CreatePage());
            }
        };

        Content = new ScrollView
        {
            Content = new StackLayout
            {
                Padding = 16,
                Spacing = 10,
                Children =
                {
                    new Label
                    {
                        Text = "Демо-клиент CSS Video API",
                        FontSize = 22,
                        FontAttributes = FontAttributes.Bold,
                    },
                    new Label
                    {
                        Text = "Адрес API. Для Android-эмулятора localhost хоста — 10.0.2.2. " +
                               "Сервер: dotnet run --project src/CssVideoApi.Host",
                        FontSize = 12,
                        TextColor = Color.FromArgb("#64748b"),
                        LineBreakMode = LineBreakMode.WordWrap,
                    },
                    urlEntry,
                    new Label { Text = "Endpoints", FontSize = 14, FontAttributes = FontAttributes.Bold },
                    list,
                },
            },
        };
    }

    private static void SaveUrl(string? url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            ApiSettings.BaseUrl = url;
        }
    }

    /// <summary>Пункт меню демо: заголовок, описание, фабрика страницы.</summary>
    public sealed record DemoItem(string Title, string Subtitle, Func<ContentPage> CreatePage);
}

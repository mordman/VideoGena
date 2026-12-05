using System.Text.Json;
using CssVideoApi.Client;

namespace CssVideoApi.Maui;

/// <summary>Демо POST /api/videos?wait=true: видео из data.json из руководства.</summary>
public sealed class InlineVideoDemoPage : DemoPageBase
{
    public InlineVideoDemoPage()
    {
        Title = "POST /api/videos?wait=true";

        // data.json из руководства — редактируется перед запуском.
        var scriptEditor = new Editor
        {
            Text = JsonSerializer.Serialize(new
            {
                width = 1280,
                height = 720,
                fps = 30,
                duration = 6,
                background = "#111111",
                scenes = new object[]
                {
                    new { text = "Привет", start = 0, end = 2, animation = "fadeIn" },
                    new { text = "Как дела", start = 2, end = 4, animation = "slideIn" },
                    new { text = "Пока", start = 4, end = 6, animation = "fadeOut" },
                },
            }, new JsonSerializerOptions { WriteIndented = true }),
            HeightRequest = 220,
            FontSize = 12,
            FontFamily = "monospace",
        };

        var renderButton = Primary("Рендер (wait=true)");
        var playButton = Primary("Скачать и открыть видео");
        playButton.IsEnabled = false;

        RenderJob? job = null;
        byte[]? video = null;

        renderButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            using var document = JsonDocument.Parse(scriptEditor.Text);
            var request = new RenderRequestDto
            {
                Name = "MAUI inline demo",
                Script = JsonSerializer.Deserialize<Dictionary<string, object?>>(scriptEditor.Text),
            };

            var client = ApiSettings.CreateClient();
            var rendered = await client.RenderAsync(request, wait: true);
            job = rendered;
            ShowResult(rendered);
            playButton.IsEnabled = rendered.IsSucceeded;
        });

        playButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            if (job is null)
            {
                return;
            }

            video ??= await ApiSettings.CreateClient().DownloadVideoAsync(job.Id);
            await OpenWithPlayerAsync(video, $"{job.Name}.mp4".Replace(' ', '_'));
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Видео из data.json", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "POST /api/videos?wait=true с inline-сценарием — тем самым data.json из руководства " +
                        "(width/height/fps/duration/scenes). wait=true — сервер ждёт готовности в том же запросе. " +
                        "Отредактируйте JSON и нажмите «Рендер»; затем «Скачать и открыть» — файл откроется системным плеером."),
                    scriptEditor,
                    renderButton,
                    playButton,
                    Busy,
                    Status,
                    ResultJson,
                },
            },
        };
    }
}

/// <summary>Демо POST /api/preview: PNG-кадр любого момента видео.</summary>
public sealed class PreviewDemoPage : DemoPageBase
{
    public PreviewDemoPage()
    {
        Title = "POST /api/preview";

        var frame = new Image { HeightRequest = 180, IsVisible = false };

        var button = Primary("Кадр t=1.0 («Привет», fadeIn ~50%)");
        button.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var png = await ApiSettings.CreateClient().RenderPreviewAsync(InlineScript(), t: 1.0);
            var path = await SaveToAppDataAsync(png, $"preview-{Guid.NewGuid():N}.png");
            frame.Source = ImageSource.FromFile(path);
            frame.IsVisible = true;
            ShowResult($"PNG получен: {png.Length:N0} байт, момент t=1.0 с.\n({path})");
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Превью-кадр", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "POST /api/preview возвращает PNG-кадр сценария в момент t — без рендера всего ролика: " +
                        "тело { \"script\": {…}, \"t\": 1.0 }. Можно передать scenarioId сохранённого сценария. " +
                        "Полезно для проверки сценария до рендера."),
                    button,
                    Busy,
                    Status,
                    frame,
                    ResultJson,
                },
            },
        };
    }

    internal static Dictionary<string, object?> InlineScript() => new()
    {
        ["width"] = 1280,
        ["height"] = 720,
        ["fps"] = 30,
        ["duration"] = 6,
        ["background"] = "#111111",
        ["scenes"] = new List<object?>
        {
            new Dictionary<string, object?> { ["text"] = "Привет", ["start"] = 0d, ["end"] = 2d, ["animation"] = "fadeIn" },
            new Dictionary<string, object?> { ["text"] = "Как дела", ["start"] = 2d, ["end"] = 4d, ["animation"] = "slideIn" },
            new Dictionary<string, object?> { ["text"] = "Пока", ["start"] = 4d, ["end"] = 6d, ["animation"] = "fadeOut" },
        },
    };
}

/// <summary>Демо GET /api/videos, GET /{id}, GET /{id}/content, DELETE /{id}.</summary>
public sealed class JobsDemoPage : DemoPageBase
{
    public JobsDemoPage()
    {
        Title = "GET /api/videos";

        var jobsList = new Label
        {
            FontSize = 12,
            FontFamily = "monospace",
            LineBreakMode = LineBreakMode.CharacterWrap,
        };

        var listButton = Primary("Список задач (все)");
        var succeededButton = Primary("Только Succeeded");
        var invalidButton = Primary("Фильтр с ошибкой (status=deleted → 400)");

        listButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var jobs = await ApiSettings.CreateClient().ListJobsAsync();
            jobsList.Text = RenderTable(jobs);
            ShowResult($"Всего задач: {jobs.Count}");
        });

        succeededButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var jobs = await ApiSettings.CreateClient().ListJobsAsync("succeeded");
            jobsList.Text = RenderTable(jobs);
            ShowResult($"Успешных задач: {jobs.Count}");
        });

        invalidButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            try
            {
                await ApiSettings.CreateClient().ListJobsAsync("deleted");
                ShowResult("Неожиданно прошло");
            }
            catch (CssVideoApiException ex)
            {
                ShowResult($"Ожидаемая ошибка {ex.StatusCode}: {string.Join("; ", ex.Errors)}");
            }
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Задачи рендеринга", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "GET /api/videos — список задач, свежие первыми; ?status=queued|rendering|encoding|succeeded|failed — фильтр " +
                        "(незвестный статус → 400). GET /api/videos/{id} — статус одной задачи; GET …/content — файл " +
                        "(409, если ещё не готов); DELETE …/{id} — удалить задачу и файл."),
                    listButton,
                    succeededButton,
                    invalidButton,
                    Busy,
                    Status,
                    ResultJson,
                    jobsList,
                },
            },
        };
    }

    private static string RenderTable(IReadOnlyList<RenderJob> jobs) =>
        jobs.Count == 0
            ? "(задач нет)"
            : string.Join("\n", jobs.Select(j =>
                $"{j.CreatedAtUtc:HH:mm:ss}  {j.Status,-9} {j.Format,-4} {j.Source,-8} {j.FrameCount,4} кадров  {j.Name}"));
}

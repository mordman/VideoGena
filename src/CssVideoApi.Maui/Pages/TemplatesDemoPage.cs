using System.Text.Json;
using CssVideoApi.Client;

namespace CssVideoApi.Maui;

/// <summary>
/// Демо POST /api/template-videos (multipart): HTML+CSS+JS-шаблон + JSON-данные подстановки +
/// звук (jingle.mp3) + настройки генерации (формат, размер, fps). Плюс превью-кадр шаблона.
/// Встроенные шаблоны: банковский отчёт (кастомный window.__seek), новогоднее поздравление
/// (чистый CSS), презентация шампуня, минимальный шаблон.
/// </summary>
public sealed class TemplatesDemoPage : DemoPageBase
{
    public TemplatesDemoPage()
    {
        Title = "Шаблоны + звук";

        var picker = new Picker { Title = "Шаблон" };
        foreach (var name in EmbeddedTemplates.All)
        {
            picker.Items.Add(name);
        }

        picker.SelectedIndex = 0;

        var frame = new Image { HeightRequest = 180, IsVisible = false };

        var previewButton = Primary("Превью-кадр (t = 1.0 c)");
        var renderButton = Primary("Рендер mp4 со звуком (wait=true)");
        var playButton = Primary("Скачать и открыть видео");
        playButton.IsEnabled = false;

        byte[]? video = null;
        string? videoFileName = null;

        previewButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var (request, name) = BuildRequest(picker, 30, "mp4");
            var png = await ApiSettings.CreateClient().RenderTemplatePreviewAsync(request, t: 1.0);
            var path = await SaveToAppDataAsync(png, $"{name}-preview-{Guid.NewGuid():N}.png");
            frame.Source = ImageSource.FromFile(path);
            frame.IsVisible = true;
            ShowResult($"Кадр шаблона «{name}» в момент t=1.0 с: {png.Length:N0} байт.");
        });

        renderButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var (request, name) = BuildRequest(picker, 30, "mp4");
            var job = await ApiSettings.CreateClient().RenderTemplateAsync(request, wait: true);
            ShowResult(job);
            if (job.IsSucceeded)
            {
                video = null;
                videoFileName = $"{name}-{job.Id}.mp4";
                playButton.IsEnabled = true;
            }
        });

        playButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            if (videoFileName is null)
            {
                return;
            }

            video ??= await ApiSettings.CreateClient().DownloadVideoAsync(
                ParseJobId(videoFileName) ?? Guid.NewGuid());
            await OpenWithPlayerAsync(video, videoFileName);
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "HTML-шаблоны + данные + звук", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "POST /api/template-videos — multipart-запрос из четырёх частей: template (HTML+CSS+JS с " +
                        "плейсхолдерами {{ключ.путь}}), data (JSON-данные подстановки), settings ({width, height, fps, " +
                        "duration, format}) и audio (.wav/.mp3). Звук mux'ится в видео и точно совпадает с ним по " +
                        "длительности: без явной duration видео берёт длину звука; при явной — звук подрезается " +
                        "или дополняется тишиной. bank-report — свой детерминированный драйвер window.__seek(t); " +
                        "new-year и shampoo — чистые CSS-анимации (generic-драйвер). Превью: POST /api/template-videos/preview."),
                    picker,
                    previewButton,
                    renderButton,
                    playButton,
                    Busy,
                    Status,
                    ResultJson,
                    frame,
                },
            },
        };
    }

    private static (TemplateRenderRequestDto Request, string Name) BuildRequest(Picker picker, int fps, string format)
    {
        var name = picker.SelectedItem as string ?? EmbeddedTemplates.BankReport;
        var html = EmbeddedTemplates.ReadHtml(name);
        var dataJson = EmbeddedTemplates.TryReadData(name);
        var audio = EmbeddedTemplates.TryReadAudio();

        return (new TemplateRenderRequestDto
        {
            TemplateHtml = html,
            DataJson = dataJson,
            Settings = new TemplateSettingsDto
            {
                Width = 1280,
                Height = 720,
                Fps = fps,
                Format = format,
                // duration не задаём: видео возьмёт длительность звука (jingle.mp3 ≈ 3 c)
                // либо duration по умолчанию (3 с), если звука нет.
            },
            Name = $"MAUI {name}",
            Audio = audio is null ? null : (audio, "jingle.mp3"),
        }, name);
    }

    private static Guid? ParseJobId(string fileName)
    {
        var parts = fileName.Split('-');
        if (Guid.TryParse(parts[^1].Replace(".mp4", ""), out var id))
        {
            return id;
        }

        return null;
    }
}

using System.Text.Json;

using CssVideoApi.Client;

namespace CssVideoApi.Maui;

/// <summary>
/// Демо библиотеки сценариев: GET/POST /api/scenarios, PUT/DELETE /{id}, POST /{id}/render?wait=true.
/// Позволяет сохранить сценарий (например, data.json из руководства), обновить, отрендерить и удалить.
/// </summary>
public sealed class ScenariosDemoPage : DemoPageBase
{
    public ScenariosDemoPage()
    {
        Title = "Библиотека сценариев";

        var lastCreatedLabel = new Label { FontSize = 12, TextColor = Color.FromArgb("#0f766e") };

        var createButton = Primary("1. Создать «MAUI Демо»");
        var listButton = Primary("2. Список");
        var renderButton = Primary("3. Рендер последнего созданного (webm)");
        var deleteButton = Primary("4. Удалить последний созданный");

        createButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var script = PreviewDemoPage.InlineScript();
            script["background"] = "#0f172a";

            var client = ApiSettings.CreateClient();
            var created = await client.CreateScenarioAsync(new SaveScenarioRequest(
                "MAUI Демо",
                "Сценарий, созданный из MAUI-приложения",
                script));

            LastCreated = created.Id;
            lastCreatedLabel.Text = $"Создан: {created.Name} ({created.Id})";
            ShowResult(created);
        });

        listButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var scenarios = await ApiSettings.CreateClient().ListScenariosAsync();
            lastCreatedLabel.Text = scenarios.Count == 0
                ? "Библиотека пуста"
                : $"Всего сценариев: {scenarios.Count}";
            ShowResult(scenarios.Select(s => new { s.Id, s.Name, s.Description }));
        });

        renderButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var id = LastCreated ?? await FindDemoScenarioAsync()
                ?? throw new InvalidOperationException(
                    "Сначала создайте сценарий кнопкой 1 или запустите сервер с сид-демо.");
            lastCreatedLabel.Text = $"Рендер {id} в webm…";

            var job = await ApiSettings.CreateClient().RenderScenarioAsync(id, format: "webm", wait: true);
            ShowResult(job);
            if (job.IsSucceeded)
            {
                var video = await ApiSettings.CreateClient().DownloadVideoAsync(job.Id);
                await OpenWithPlayerAsync(video, $"scenario-{job.Id}.webm");
            }
        });

        deleteButton.Clicked += async (_, _) => await RunAsync(async () =>
        {
            var id = LastCreated ?? await FindDemoScenarioAsync()
                ?? throw new InvalidOperationException("Удалять нечего — создайте сценарий кнопкой 1.");

            await ApiSettings.CreateClient().DeleteScenarioAsync(id);
            LastCreated = null;
            lastCreatedLabel.Text = $"Удалён: {id}";
            ShowResult($"Сценарий {id} удалён.");
        });

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 12,
                Children =
                {
                    new Label { Text = "Библиотека сценариев", FontSize = 20, FontAttributes = FontAttributes.Bold },
                    Description(
                        "POST /api/scenarios — сохранить шаблон-сценарий (имя уникально, 409 при дубликате); " +
                        "GET — список; PUT /{id} — обновить; DELETE /{id} — удалить; " +
                        "POST /{id}/render?wait=true — рендер по id (в примере — webm). " +
                        "Сценарий для кнопки 1 — тот же data.json из руководства."),
                    createButton,
                    listButton,
                    renderButton,
                    deleteButton,
                    lastCreatedLabel,
                    Busy,
                    Status,
                    ResultJson,
                },
            },
        };
    }

    private Guid? LastCreated { get; set; }

    private async Task<Guid?> FindDemoScenarioAsync()
    {
        var scenarios = await ApiSettings.CreateClient().ListScenariosAsync();
        return scenarios.FirstOrDefault(s => s.Name.StartsWith("MAUI Демо", StringComparison.Ordinal))?.Id
            ?? scenarios.FirstOrDefault()?.Id;
    }
}

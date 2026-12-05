# CSS Video API (VideoGena)

REST-сервис на **C# / .NET 10**, превращающий JSON-сценарии (data.json) и HTML+CSS+JS-шаблоны (со звуком!) в видео — серверная реализация руководства «Как сделать видео из CSS-анимации: HTML + CSS + JS + JSON».

Сценарий — это таймлайн из сцен (тексты, окна времени, анимации). Сервис собирает автономную HTML-страницу со стилями `#stage`/`#scene` и CSS `@keyframes` из руководства, затем детерминированно, кадр за кадром, ставит таймлайн в нужный момент времени через Web Animations API (`pause()` + `currentTime`) и снимает скриншоты в headless Chromium (Playwright). Кадры передаются в ffmpeg по конвейеру (`image2pipe`) и собираются в MP4 / WebM / GIF. Это серверный аналог «Способа Б» (timecut + ffmpeg): кадр зависит только от `t`, а не от системных часов.

Помимо сценариев, есть режим **шаблонов**: вы загружаете свой HTML+CSS+JS-шаблон, JSON с данными подстановки, звук (WAV/MP3) и настройки генерации — сервис подставляет данные, измеряет длительность звука (ffprobe), рендерит детерминированные кадры и mux'ит звук в видео так, что дорожки совпадают по длительности до миллисекунды.

```
data.json → POST /api/videos → очередь (Channel) → воркер
                                                ├─ StageHtmlBuilder: HTML-сцена + CSS-анимации + window.__seek(t)
                                                ├─ PlaywrightFrameRenderer: headless Chromium, кадр = f(t)
                                                ├─ FfmpegVideoEncoder: PNG-конвейер → ffmpeg → mp4/webm/gif
                                                └─ LocalVideoStorage: атомарное сохранение файла
                                                                        ↓
                                              GET /api/videos/{id} — статус, GET /api/videos/{id}/content — файл

HTML-шаблон+данные+звук → POST /api/template-videos (multipart)
                                                ├─ TemplateComposer: {{подстановки}} + window.__data/__duration
                                                ├─ IAudioProbe (ffprobe): длительность звука → длительность видео
                                                ├─ TemplatePlaywrightRenderer: свой __seek(t) или generic-драйвер
                                                └─ FfmpegVideoEncoder: кадры + звук (apad + -t) → дорожки совпадают
```

В репозитории: сервер (Clean Architecture, 247 автотестов), .NET MAUI-приложение-демо по всем endpoint'ам и библиотека-клиент `CssVideoApi.Client`.

## Возможности

- **Гибридная модель рендера**: `POST /api/videos` — асинхронно (202 + опрос статуса), `POST /api/videos?wait=true` — дождаться готовности в одном запросе.
- **HTML-шаблоны + данные + звук**: `POST /api/template-videos` (multipart) — свой HTML+CSS+JS, `{{подстановки}}` из JSON, звук WAV/MP3, настройки (формат, размер, fps, длительность). Звук точно совпадает с видео: без явной длительности видео берёт длину звука; при явной — звук подрезается/дополняется тишиной (ffmpeg `apad` + `-t`).
- **Библиотека сценариев**: сохраняйте шаблоны (`/api/scenarios`) и рендерите их по id.
- **11 CSS-анимаций**: `fadeIn`, `fadeOut`, `slideIn`, `slideInRight`, `slideUp`, `slideDown`, `zoomIn`, `zoomOut`, `bounceIn`, `flipIn`, `blurIn` — каталог отдаётся через `/api/animations`.
- **Превью без рендера ролика**: `/api/preview` и `/api/template-videos/preview` возвращают PNG-кадр любого момента.
- **Три формата**: mp4 (H.264 + faststart, AAC), webm (VP9, Opus), gif (палитра, без звука).
- **Clean Architecture + SOLID**: домен без внешних зависимостей, Application работает через интерфейсы, Infrastructure — подключаемые реализации (Playwright, ffmpeg/ffprobe, Channel-очередь, in-memory-репозитории, локальное хранилище).
- **MAUI-приложение** (`src/CssVideoApi.Maui`): демо-клиент по каждому endpoint'у со встроенными шаблонами и звуком.
- **247 автотестов** (xUnit + Moq): доменные инварианты, конвейер рендера, шаблоны, аргументы ffmpeg, реальные ffmpeg/ffprobe (включая проверку синхронизации звук↔видео) и Chromium (с auto-skip, если их нет в окружении), интеграционные API-тесты на WebApplicationFactory, тесты клиентской библиотеки.
- **Docker**: многоэтапная сборка (сборка → тесты → публикация), системный Chromium + ffmpeg, healthcheck, том для видео.

## Быстрый старт (локально)

Требуются [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), `ffmpeg` в PATH и браузеры Playwright.

```bash
# 1. Браузеры Playwright для Chromium (однократно; ~260 МБ)
#    (Node-инструмент и .NET-пакет Playwright используют один каталог браузеров)
npm exec --yes playwright@1.65.2 install chromium

# 2. Запуск API
cd src/CssVideoApi.Host
dotnet run
# Слушает http://localhost:5178 (свой порт: dotnet run --urls http://localhost:8080)

# 3. Здоровье: рендерер (Chromium), кодировщик (ffmpeg), хранилище
curl -s http://localhost:5178/api/health
```

Первое видео — data.json из руководства (ждём готовности в запросе). Тело = `samples/data.json`, обёрнутый в `script`:

```bash
cat > /tmp/body.json <<'EOF'
{
  "script": {
    "width": 1280, "height": 720, "fps": 30, "duration": 6,
    "scenes": [
      { "text": "Привет",   "start": 0, "end": 2, "animation": "fadeIn" },
      { "text": "Как дела", "start": 2, "end": 4, "animation": "slideIn" },
      { "text": "Пока",     "start": 4, "end": 6, "animation": "fadeOut" }
    ]
  }
}
EOF
curl -s -X POST "http://localhost:5178/api/videos?wait=true" \
  -H "Content-Type: application/json" -d @/tmp/body.json | python3 -m json.tool
```

Ответ (200 — готово сразу, 202 — ещё в работе, повторите позже):

```json
{
  "id": "e71941fa-347c-4562-8604-003b79050323",
  "name": "Демо из руководства",
  "status": "Succeeded",
  "source": "Inline",
  "format": "mp4",
  "spec": { "width": 1280, "height": 720, "fps": 30, "duration": 6 },
  "frameCount": 180,
  "output": {
    "fileName": "e71941fa-….mp4",
    "sizeBytes": 38790,
    "contentType": "video/mp4",
    "downloadUrl": "/api/videos/e71941fa-…/content"
  },
  "renderTimeMs": 8505.7
}
```

Скачивание:

```bash
JOB_ID=e71941fa-347c-4562-8604-003b79050323
curl -s -o demo.mp4 "http://localhost:5178/api/videos/$JOB_ID/content"
ffprobe -v error -show_entries stream=codec_name,width,height,r_frame_rate,nb_frames \
  -of default=noprint_wrappers=1 demo.mp4
# codec_name=h264 / width=1280 / height=720 / r_frame_rate=30/1 / nb_frames=180
```

Swagger UI: `http://localhost:5178/swagger` (в среде Development).

## Сценарий (data.json)

```jsonc
{
  "width": 1280,          // 64–3840, чётное (требование yuv420p)
  "height": 720,          // 64–2160, чётное
  "fps": 30,              // 1–60
  "duration": 6,          // 0.5–60 c; кадров = ceil(duration×fps) ≤ 1800
  "background": "#111111", // hex #RGB/#RRGGBB, по умолчанию #111111
  "scenes": [
    {
      "text": "Привет",       // текст сцены, ≤ 200 символов
      "start": 0,             // секунды, ≥ 0
      "end": 2,               // > start, ≥ start+0.05, ≤ duration
      "animation": "fadeIn",  // из каталога /api/animations
      "color": "#ffffff",     // опц.: цвет текста
      "fontSize": 96,         // опц.: размер шрифта, 8–512
      "background": "#222222" // опц.: фон сцены
    }
  ]
}
```

Правила: хотя бы одна сцена (≤ 50); сцены не перекрываются по времени (пробелы между сценами допустимы — пустой фон); неизвестные поля запроса дают 400 (опечатки не игнорируются молча).

## Endpoints

| Метод | Путь | Назначение |
|---|---|---|
| POST | `/api/videos?wait=true` | Запустить рендер (inline `script` или `scenarioId`; `format`: mp4/webm/gif, опц. `name`). 202+`Location` сразу, 200 по готовности при `wait` |
| GET | `/api/videos?status=succeeded` | Список задач (свежие первыми), фильтр по статусу |
| GET | `/api/videos/{id}` | Статус задачи |
| GET | `/api/videos/{id}/content` | Скачать файл (409, если ещё рендерится) |
| DELETE | `/api/videos/{id}` | Удалить задачу и файл |
| GET | `/api/scenarios` · POST | Библиотека шаблонов: список / создать (имя уникально, 409 при дубликате) |
| GET/PUT/DELETE | `/api/scenarios/{id}` | Прочитать / обновить / удалить сценарий |
| POST | `/api/scenarios/{id}/render?wait=true` | Рендер сохранённого сценария; тело: `{ "format": "webm", "name": "…" }` |
| POST | `/api/preview` | PNG-кадр в момент `t`: `{ "scenarioId": "…", "t": 1.5 }` или `{ "script": {…}, "t": 1.5 }` |
| POST | `/api/template-videos?wait=true` | Рендер из HTML-шаблона (multipart): `template` + `data` + `settings` + `audio` + `name` |
| POST | `/api/template-videos/preview` | PNG-кадр шаблона в момент `t` (те же части + поле `t`) |
| GET | `/api/animations` · `/api/animations/{name}` | Каталог CSS-анимаций (11 шт., с описаниями и длительностями) |
| GET | `/api/stats` | Счётчики: задачи по статусам, кадры, байты, глубина очереди, uptime |
| GET | `/api/health` | 200 — ok; 503 — хранилище недоступно; состояния компонентов (renderer/encoder/storage) |

Ошибки — ProblemDetails: 400 (`errors: [...]` — список ошибок валидации по полям), 404, 409, 503 (очередь заполнена).

### Примеры

Сохранить шаблон и рендерить по id:

```bash
SC=$(curl -s -X POST http://localhost:5178/api/scenarios \
  -H 'Content-Type: application/json' \
  -d '{ "name": "Промо 1080p", "script": '"$(cat samples/promo-1080p.json)"' }')
SC_ID=$(echo "$SC" | python3 -c 'import sys,json;print(json.load(sys.stdin)["id"])')

# webm, дождаться готовности
curl -s -X POST "http://localhost:5178/api/scenarios/$SC_ID/render?wait=true" \
  -H 'Content-Type: application/json' -d '{"format":"webm"}' | python3 -m json.tool

# превью середины ролика
curl -s -X POST http://localhost:5178/api/preview \
  -H 'Content-Type: application/json' \
  -d '{"scenarioId":"'"$SC_ID"'","t":4.0}' -o preview.png
```

Асинхронный режим (202 → опрос → скачивание):

```bash
RESP=$(curl -s -D headers.txt -X POST http://localhost:5178/api/videos \
  -H 'Content-Type: application/json' -d @/tmp/body.json)
ID=$(echo "$RESP" | python3 -c 'import sys,json;print(json.load(sys.stdin)["id"])')
# Location и Retry-After уже в headers.txt
until [ "$(curl -s http://localhost:5178/api/videos/$ID | python3 -c 'import sys,json;print(json.load(sys.stdin)["status"])')" = "Succeeded" ]; do
  sleep 2
done
curl -s -o result.mp4 "http://localhost:5178/api/videos/$ID/content"
```

## Шаблоны HTML + данные + звук (POST /api/template-videos)

`multipart/form-data` из четырёх частей (+ опциональное имя задачи):

| Часть | Тип | Описание |
|---|---|---|
| `template` | файл text/html (обязательно) | HTML+CSS+JS-шаблон с плейсхолдерами |
| `data` | JSON-строка | данные подстановки (объект) |
| `settings` | JSON-строка | `{ "width": 1280, "height": 720, "fps": 30, "duration": 6, "format": "mp4" }` — всё опционально |
| `audio` | файл .wav/.mp3 | звук; mp4→AAC, webm→Opus; gif звук не поддерживает (400) |
| `name` | строка | имя задачи |

```bash
curl -s -X POST "http://localhost:5178/api/template-videos?wait=true" \
  -F "template=@samples/templates/bank-report.html;type=text/html" \
  -F "data=<samples/templates/bank-report.data.json;type=application/json" \
  -F 'settings={"width":1280,"height":720,"fps":30};type=application/json' \
  -F "audio=@samples/templates/jingle.mp3" \
  -F "name=Банковский отчёт" | python3 -m json.tool

# превью-кадр шаблона в момент t=2.5 без рендера ролика
curl -s -X POST http://localhost:5178/api/template-videos/preview \
  -F "template=@samples/templates/new-year.html;type=text/html" \
  -F "data=<samples/templates/new-year.data.json;type=application/json" \
  -F "t=2.5" -o preview.png
```

**Как работает звук.** ffprobe измеряет длительность дорожки; если `settings.duration` не задана, видео берёт длину звука (округлением вверх до целого кадра, чтобы накрыть звук целиком). Если `duration` задана — она приоритетнее: ffmpeg приводит звук в точности к длине видео (`apad` досыпает тишину, `-t` срезает лишнее). В результате дорожки совпадают по длительности — это проверено автотестами и E2E (h264 3.033 c + AAC 3.033 c).

### Конвенции шаблона

- `{{ключ.путь}}` — подстановка значений из `data` (числа, строки, bool; массивы по индексу: `{{accounts.0.name}}`). Оставшиеся `{{…}}` не заменяются — так проще найти пропущенные ключи.
- `window.__data` — весь объект данных (для JS шаблона: списки, циклы и т.п.).
- `window.__duration` — длительность видео в секундах (с учётом звука).
- Детерминированность: если шаблон определяет `window.__seek(t)` — рендерер вызывает его для каждого кадра (полный контроль, см. `bank-report.html`: числа «набегают» по t). Иначе — generic-драйвер: все CSS-анимации страницы ставятся в момент `t` (`pause()` + `currentTime = t·1000`) — работает с обычными CSS `animation` и `animation-delay` (см. `new-year.html`, `shampoo.html`).
- Внешние ресурсы (картинки/шрифты) — только inline (`data:` URI): страница рендерится офлайн.
- Лимиты: шаблон ≤ 512 КБ, данные ≤ 256 КБ, звук ≤ 25 МБ, длительность 0.5–60 c, ≤ 1800 кадров.

### Шаблоны-примеры (samples/templates)

| Шаблон | Сложность | Что демонстрирует |
|---|---|---|
| `intro-minimal.html` | минимальная | одна CSS-анимация + `{{подстановки}}` |
| `new-year.html` | средняя | чистый CSS: снег (бесконечные анимации), фейерверки с задержками, данные о получателе |
| `shampoo.html` | средняя+ | товарная карточка: флакон на CSS, список преимуществ строится из `window.__data` и появляется по очереди |
| `bank-report.html` | высокая | собственный детерминированный драйвер `window.__seek(t)`: строки таблицы и гистограмма появляются последовательно, суммы «набегают» по t |
| `jingle.mp3` | — | демо-звук 3.03 c (C-E-G аккорд с фейдами) — приложите любой WAV/MP3 |

К каждому шаблону — парный `*.data.json` с данными подстановки.

## Клиентская библиотека (CssVideoApi.Client)

Типизированный клиент всех endpoint'ов (net10.0) — используется MAUI-приложением, подходит и для консольных сервисов:

```csharp
using CssVideoApi.Client;

var api = new CssVideoApiClient(new HttpClient
{
    BaseAddress = new Uri("http://localhost:5178"),
    Timeout = TimeSpan.FromMinutes(10),
});

// здоровье и каталог
var health = await api.GetHealthAsync();
var animations = await api.ListAnimationsAsync();

// видео из data.json
var job = await api.RenderAsync(new RenderRequestDto
{
    Name = "демо",
    Script = JsonSerializer.Deserialize<Dictionary<string, object?>>(File.ReadAllText("samples/data.json")),
}, wait: true);
await File.WriteAllBytesAsync("demo.mp4", await api.DownloadVideoAsync(job.Id));

// видео из HTML-шаблона со звуком
var templateJob = await api.RenderTemplateAsync(new TemplateRenderRequestDto
{
    TemplateHtml = await File.ReadAllTextAsync("samples/templates/bank-report.html"),
    DataJson = await File.ReadAllTextAsync("samples/templates/bank-report.data.json"),
    Settings = new TemplateSettingsDto { Width = 1280, Height = 720, Fps = 30 },
    Audio = (await File.ReadAllBytesAsync("samples/templates/jingle.mp3"), "jingle.mp3"),
}, wait: true);

// превью-кадр шаблона
var png = await api.RenderTemplatePreviewAsync(new TemplateRenderRequestDto
{
    TemplateHtml = "<html><body>{{title}}</body></html>",
    DataJson = """{"title":"Привет"}""",
}, t: 1.0);
```

Ошибки API (`CssVideoApiException`) несут HTTP-статус и список ошибок валидации из ProblemDetails.

## MAUI-приложение (демо-клиент)

`src/CssVideoApi.Maui` — приложение .NET MAUI (Android, iOS, Mac Catalyst, Windows) с демо по **каждому endpoint'у**: health, stats, каталог анимаций, CRUD сценариев, рендер inline-видео и по id, превью-кадры, список задач, шаблоны со звуком. Все шаблоны из `samples/templates` и `jingle.mp3` зашиты в приложение (EmbeddedResource) — доступны офлайн. На экране каждого демо — краткое описание, как пользоваться соответствующим endpoint'ом.

Запуск: откройте решение в Visual Studio (или VS Code с .NET MAUI) и запустите `CssVideoApi.Maui` как startup-проект. Требуется [.NET MAUI workload](https://learn.microsoft.com/dotnet/maui/get-started/installation) (входит в Visual Studio):

```bash
dotnet workload install maui   # если workload'ов нет
dotnet build src/CssVideoApi.Maui -f net10.0-windows10.0.19041.0 -p:EnableWindowsTargeting=true
```

Приложение обращается к API по адресу, указанному на главном экране (сохраняется между запусками). Для Android-эмулятора по умолчанию подставляется `http://10.0.2.2:5178` (localhost хоста).

Важно: проверка компиляции выполнялась на Linux CI (`IncludeWindowsTarget=true` + `EnableWindowsTargeting=true`); финальная упаковка WinUI-XAML и запуск требуют Windows/Android/macOS с установленными workload'ами — код платформенных точек входа взят из официального шаблона MAUI.

## Тесты

```bash
./run-tests.sh          # последовательно, стабильно на машинах с низким лимитом потоков
# или: dotnet test CssVideoApi.slnx
```

| Проект | Что проверяет |
|---|---|
| `Domain.Tests` (59) | Инварианты RenderSpec/Scene/VideoScript, конечный автомат RenderJob (вкл. задачи-шаблоны), каталог анимаций |
| `Application.Tests` (62) | Валидатор DTO, ScriptResolver, RenderService (?wait, переполнение очереди), конвейер рендера (вкл. шаблонную ветку с аудио и очисткой payload), TemplatePreparer (длительность из звука, форматы, лимиты), сервисы сценариев/статистики/health/preview (Moq) |
| `Infrastructure.Tests` (68) | Аргументы ffmpeg по форматам и со звуком (`apad`+`-t`), TemplateComposer (подстановки, экранирование `</script>`), репозитории, payload-store, хранилище, очередь (enqueue/wait/notify/timeout); **реальные** ffprobe, ffmpeg-кодирование (mp4/webm/gif) и Chromium-рендер сцен и шаблонов — с авто-skip, если в окружении их нет |
| `Api.Tests` (45) | Полные HTTP-сценарии через WebApplicationFactory: CRUD сценариев, рендер с `?wait` и без, 409/404/400, строгий JSON, превью, multipart-запросы шаблонов со звуком (длительность из аудио, gif+audio → 400), health, stats |
| `Client.Tests` (13) | Формирование всех запросов клиентской библиотеки (multipart-части, `?wait`, фильтры), разбор ответов, ProblemDetails-ошибки |

## Docker

```bash
# Сборка (внутри прогоняются все тесты, затем публикация)
docker build -t css-video-api .

# Запуск: http://localhost:8080
docker run -d --name css-video-api -p 8080:8080 -v css-videos:/app/data css-video-api

# Или compose (том для видео + healthcheck + restart)
docker compose up -d
curl -s http://localhost:8080/api/health | python3 -m json.tool
```

Образ использует **системный Chromium** из apt (`RENDERING__CHROMIUMEXECUTABLEPATH=/usr/bin/chromium`) — браузеры Playwright в образ не нужны. При явном пути рендерер сам добавляет `--no-sandbox --disable-dev-shm-usage` (контейнер). Готовые видео — в volume `/app/data` (`STORAGE__ROOT`).

Замечание: сборка образа включает шаг `dotnet test` — тесты, требующие реальных Chromium/ffmpeg, в sdk-образе автоматически пропускаются; остальные обязаны пройти.

## Конфигурация

`appsettings.json` (переопределяется переменными окружения `Section__Key`, например `Render__SyncWaitTimeoutSeconds=180`):

| Секция | Ключ | По умолчанию | Описание |
|---|---|---|---|
| `Render` | `SyncWaitTimeoutSeconds` | 120 | Таймаут `?wait=true`, с |
| | `QueueCapacity` | 100 | Вместимость очереди задач; переполнение → 503 |
| | `WorkerCount` | 1 | Воркеров рендера (1 = последовательно, детерминированно) |
| `Rendering` | `ChromiumExecutablePath` | null | Пусто — браузеры Playwright (`PLAYWRIGHT_BROWSERS_PATH`); путь — системный Chromium/Chrome |
| | `LaunchArgs` | [] | Доп. флаги запуска браузера |
| | `NavigationTimeoutMs` / `ScreenshotTimeoutMs` | 15000 | Таймауты Playwright |
| `Encoding` | `FfmpegPath` | ffmpeg | Путь к ffmpeg |
| | `FfprobePath` | ffprobe | Путь к ffprobe (длительность звука шаблонов) |
| `Storage` | `Root` | data/videos | Каталог готовых видео |
| — | `SeedDemoScenario` | true | Добавить демо-сценарий из руководства при старте |

## Как добавить свою анимацию

1. **Домен** (`src/CssVideoApi.Domain/AnimationCatalog.cs`) — имя, описание, длительность:

```csharp
new("rotateIn", "Вращение (rotate −180° → 0)", 800),
```

2. **Инфраструктура** (`src/CssVideoApi.Infrastructure/Rendering/CssAnimations.cs`) — keyframes и easing:

```csharp
["rotateIn"] = new(
    "@keyframes rotateIn { from { transform: rotate(-180deg) } to { transform: rotate(0) } }",
    "cubic-bezier(.22,.68,.36,1)"),
```

Больше ничего: `/api/animations` отдаст её автоматически, `StageHtmlBuilder` включит CSS, а `AnimationCatalogTests.All_NamesAreUnique` проверит целостность. В `StageHtmlBuilderTests.Build_GeneratesCssForEveryCatalogAnimation` новый CSS попадёт в проверку автоматически.

## Замены для продакшена

Слои меняются через реализацию интерфейсов в Infrastructure (+ регистрация в `DependencyInjection.cs`):

- `IScenarioRepository` / `IRenderJobRepository` → EF Core / PostgreSQL (сейчас in-memory; данные живут до рестарта);
- `IVideoStorage` → S3-совместимое хранилище (сейчас локальный каталог с атомарной записью);
- `IRenderQueue` → отдельный worker-сервис поверх RabbitMQ/Redis (сейчас in-proc Channel + `BackgroundService`).

## Структура

```
CssVideoApi.slnx
src/
  CssVideoApi.Domain/           # сущности, инварианты, каталог анимаций, лимиты — без зависимостей
  CssVideoApi.Application/      # интерфейсы (IFrameRenderer, ITemplateRenderer, IVideoEncoder, IAudioProbe,
                                # IVideoStorage, IRenderQueue, IRenderPayloadStore, ITemplateComposer…),
                                # DTO, валидатор, TemplatePreparer, сервисы, конвейер рендера
  CssVideoApi.Infrastructure/   # PlaywrightBrowserHost (общий Chromium), PlaywrightFrameRenderer,
                                # TemplatePlaywrightRenderer, TemplateComposer ({{}} + __data/__duration),
                                # FfmpegVideoEncoder (image2pipe + звук apad/-t), FfprobeAudioProbe,
                                # Channel-очередь, воркер, in-memory-репозитории, LocalVideoStorage
  CssVideoApi.Host/             # контроллеры (в т.ч. multipart TemplateVideosController), DI, Swagger
  CssVideoApi.Client/           # типизированный клиент всех endpoint'ов (используется MAUI и не только)
  CssVideoApi.Maui/             # .NET MAUI демо-приложение: 8 демо по всем endpoint'ам
                                # + встроенные шаблоны и jingle.mp3 (EmbeddedResource)
tests/                          # 5 тестовых проектов (247 тестов)
samples/                        # data.json, промо-1080p, короткий GIF
  templates/                    # bank-report, new-year, shampoo, intro-minimal + *.data.json + jingle.mp3
Dockerfile · docker-compose.yml · .dockerignore · run-tests.sh
```

## Ограничения

- Репозитории и сценарии in-memory: после рестарта сервиса статистика и задачи сбрасываются (файлы видео сохраняются в `Storage:Root`); полезная нагрузка задач-шаблонов живёт до терминального статуса.
- Один воркер по умолчанию: длинные рендеры выполняются последовательно (это цена детерминированности; `Render:WorkerCount` поднимает параллелизм).
- Кадры и звук до кодирования держатся в памяти — лимиты (60 с × 60 fps, 3840×2160, звук ≤ 25 МБ) защищают от переполнения; для длинных роликов нужна потоковая реализация `IFrameRenderer`/`IVideoEncoder`.
- `?wait=true` при остановке сервиса может оставить задачу в статусе Rendering (см. `RenderPipelineExecutor`).
- GIF не поддерживает звуковую дорожку — при передаче `audio` с `format=gif` вернётся 400.
- Тесты: на машинах с низким системным лимитом потоков (kernel.threads-max) запускайте `run-tests.sh` — он выполняет проекты последовательно; интеграционные тесты Chromium/ffmpeg автоматически пропускаются, если инструменты не установлены.

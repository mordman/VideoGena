using System.Text.Json;
using CssVideoApi.Application.Abstractions;
using CssVideoApi.Application.Dtos;
using CssVideoApi.Application.Exceptions;
using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.ValueObjects;

namespace CssVideoApi.Application.Services;

/// <summary>Результат подготовки шаблона к рендеру.</summary>
public sealed record PreparedTemplate(RenderSpec Spec, OutputFormat Format, AudioTrack? Audio, string Html);

/// <summary>
/// Общая валидация и сборка шаблона для рендера и превью:
/// проверка лимитов, JSON-данных, звука (ffprobe) и подстановки в HTML.
/// </summary>
public sealed class TemplatePreparer(ITemplateComposer composer, IAudioProbe audioProbe)
{
    /// <summary>Длительность по умолчанию, когда ни звук, ни settings.duration не заданы.</summary>
    public const double DefaultDurationSeconds = 3;

    public async Task<PreparedTemplate> PrepareAsync(TemplateRenderInput input, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);

        var errors = new List<string>();

        // Шаблон.
        if (string.IsNullOrWhiteSpace(input.TemplateHtml))
        {
            errors.Add("template обязателен: HTML/CSS/JS-файл шаблона.");
        }
        else if (input.TemplateHtml.Length > TemplateLimits.MaxTemplateBytes)
        {
            errors.Add($"template больше {TemplateLimits.MaxTemplateBytes / 1024} КБ.");
        }

        // Данные подстановки.
        if (!string.IsNullOrWhiteSpace(input.DataJson))
        {
            if (input.DataJson.Length > TemplateLimits.MaxDataBytes)
            {
                errors.Add($"data больше {TemplateLimits.MaxDataBytes / 1024} КБ.");
            }
            else if (!IsJsonObject(input.DataJson))
            {
                errors.Add("data не является корректным JSON-объектом.");
            }
        }

        // Формат.
        if (!OutputFormatExtensions.TryParse(input.Settings.Format, out var format))
        {
            errors.Add($"settings.format '{input.Settings.Format}' не поддерживается; доступные: mp4, webm, gif.");
        }

        // Звук.
        var audio = input.Audio;
        if (audio is not null)
        {
            var extension = Path.GetExtension(audio.Value.FileName).ToLowerInvariant();
            if (!TemplateLimits.AllowedAudioExtensions.Contains(extension))
            {
                errors.Add($"audio '{audio.Value.FileName}': разрешены только {string.Join("/", TemplateLimits.AllowedAudioExtensions)}.");
            }
            else if (audio.Value.Content.Length > TemplateLimits.MaxAudioBytes)
            {
                errors.Add($"audio больше {TemplateLimits.MaxAudioBytes / 1024 / 1024} МБ.");
            }
            else if (audio.Value.Content.Length == 0)
            {
                errors.Add("audio пустой.");
            }
            else if (format == OutputFormat.Gif)
            {
                errors.Add("GIF не поддерживает звуковую дорожку — уберите audio или выберите mp4/webm.");
            }
        }

        // Базовые ограничения спецификации.
        var width = input.Settings.Width ?? 1280;
        var height = input.Settings.Height ?? 720;
        var fps = input.Settings.Fps ?? 30;
        var duration = input.Settings.Duration;
        errors.AddRange(RenderSpec.Validate(width, height, fps, duration ?? DefaultDurationSeconds));

        if (errors.Count > 0)
        {
            throw new ValidationException([.. errors]);
        }

        // Звук: длительность и трек.
        AudioTrack? audioTrack = null;
        var durationTakenFromAudio = false;
        if (audio is not null)
        {
            double audioDuration;
            try
            {
                audioDuration = await audioProbe.ProbeDurationAsync(
                    new AudioTrack(audio.Value.Content, audio.Value.FileName, 0), cancellationToken);
            }
            catch (Exception ex)
            {
                throw new ValidationException([$"audio '{audio.Value.FileName}' не удалось разобрать: {ex.Message}"]);
            }

            if (audioDuration <= 0 || !double.IsFinite(audioDuration))
            {
                throw new ValidationException([$"audio '{audio.Value.FileName}': некорректная длительность {audioDuration:0.###} с."]);
            }

            if (duration is null)
            {
                // Звук задаёт длительность: округляем вверх до целого кадра,
                // чтобы видео накрыло звук целиком.
                var frames = (int)Math.Ceiling(audioDuration * fps);
                duration = frames / (double)fps;
                durationTakenFromAudio = true;
            }

            // Явная duration приоритетнее: лишний звук подрежется,
            // недостающее добьётся тишиной (ffmpeg apad + -shortest).
            audioTrack = new AudioTrack(audio.Value.Content, audio.Value.FileName, audioDuration);
        }

        duration ??= DefaultDurationSeconds;

        var specErrors = RenderSpec.Validate(width, height, fps, duration.Value);
        if (specErrors.Count > 0)
        {
            // Если длительность вычислена из звука, поясняем это в сообщении об ошибке.
            throw new ValidationException(
                [.. specErrors.Select(e => durationTakenFromAudio
                    ? $"звук ({duration.Value:0.###} с) даёт слишком длинное видео: {e}"
                    : e)]);
        }

        var spec = RenderSpec.Create(width, height, fps, duration.Value);

        // Подстановка данных и инъекция window.__data / window.__duration.
        string finalHtml;
        try
        {
            finalHtml = composer.Compose(input.TemplateHtml, input.DataJson, spec);
        }
        catch (Exception ex)
        {
            throw new ValidationException([$"template не удалось собрать: {ex.Message}"]);
        }

        return new PreparedTemplate(spec, format, audioTrack, finalHtml);
    }

    private static bool IsJsonObject(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

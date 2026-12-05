using CssVideoApi.Application.Dtos;
using CssVideoApi.Domain;
using CssVideoApi.Domain.Common;
using CssVideoApi.Domain.Entities;
using CssVideoApi.Domain.ValueObjects;
using static CssVideoApi.Domain.Common.VideoLimits;

namespace CssVideoApi.Application.Validation;

/// <summary>Результат валидации сценария: готовый доменный объект или список ошибок.</summary>
public sealed record VideoScriptValidationResult(VideoScript? Script, IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>
/// Валидация DTO сценария. Правила-инварианты живут в домене
/// (RenderSpec.Validate / Scene.Validate / VideoScript.Validate) — здесь только
/// разбор DTO, применение значений по умолчанию и человекочитаемые префиксы "scenes[i]".
/// </summary>
public sealed class VideoScriptValidator
{
    public VideoScriptValidationResult Validate(VideoScriptDto dto)
    {
        var errors = new List<string>();

        if (dto.Width is null)
        {
            errors.Add("width обязателен.");
        }

        if (dto.Height is null)
        {
            errors.Add("height обязателен.");
        }

        if (dto.Fps is null)
        {
            errors.Add("fps обязателен.");
        }

        if (dto.Duration is null)
        {
            errors.Add("duration обязательна.");
        }

        if (dto.Scenes is null)
        {
            errors.Add("scenes обязательны.");
        }

        if (errors.Count > 0)
        {
            return new VideoScriptValidationResult(null, errors);
        }

        // Инварианты спецификации — единый источник правил в домене.
        errors.AddRange(RenderSpec.Validate(dto.Width!.Value, dto.Height!.Value, dto.Fps!.Value, dto.Duration!.Value));

        // Фон.
        var background = string.IsNullOrWhiteSpace(dto.Background) ? DefaultBackground : dto.Background.Trim();
        if (!Guard.IsValidHexColor(background))
        {
            errors.Add($"background '{background}' не является hex-цветом (#RGB или #RRGGBB).");
        }

        // Сцены.
        var scenes = new List<Scene>();
        if (dto.Scenes!.Count == 0)
        {
            errors.Add("scenes не может быть пустым — нужно хотя бы одна сцена.");
        }
        else if (dto.Scenes.Count > MaxScenes)
        {
            errors.Add($"scenes содержит {dto.Scenes.Count} сцен, максимум {MaxScenes}.");
        }
        else
        {
            for (var i = 0; i < dto.Scenes.Count; i++)
            {
                var sceneDto = dto.Scenes[i];
                var sceneErrors = ValidateScene(sceneDto, out var scene);
                errors.AddRange(sceneErrors.Select(e => $"scenes[{i}]: {e}"));
                if (scene is not null)
                {
                    scenes.Add(scene);
                }
            }
        }

        // Межсценовые правила (наложение, выход за duration) — в домене.
        if (errors.Count == 0)
        {
            var spec = RenderSpec.Create(dto.Width!.Value, dto.Height!.Value, dto.Fps!.Value, dto.Duration!.Value);
            var scriptErrors = VideoScript.Validate(spec, background, scenes);
            if (scriptErrors.Count > 0)
            {
                errors.AddRange(scriptErrors);
            }
            else
            {
                return new VideoScriptValidationResult(VideoScript.Create(spec, background, scenes), []);
            }
        }

        return new VideoScriptValidationResult(null, errors);
    }

    private static IReadOnlyList<string> ValidateScene(SceneDto dto, out Scene? scene)
    {
        scene = null;
        var errors = new List<string>();

        if (dto.Start is null)
        {
            errors.Add("start обязателен.");
        }

        if (dto.End is null)
        {
            errors.Add("end обязателен.");
        }

        if (string.IsNullOrEmpty(dto.Animation))
        {
            errors.Add("animation обязателен.");
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        var text = dto.Text ?? string.Empty;
        errors.AddRange(
            Scene.Validate(
                text,
                dto.Start!.Value,
                dto.End!.Value,
                dto.Animation,
                string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim(),
                dto.FontSize,
                string.IsNullOrWhiteSpace(dto.Background) ? null : dto.Background.Trim()));

        if (errors.Count == 0)
        {
            scene = Scene.Create(
                text,
                dto.Start!.Value,
                dto.End!.Value,
                dto.Animation!,
                string.IsNullOrWhiteSpace(dto.Color) ? null : dto.Color.Trim(),
                dto.FontSize,
                string.IsNullOrWhiteSpace(dto.Background) ? null : dto.Background.Trim());
        }

        return errors;
    }
}

namespace CssVideoApi.Application.Abstractions;

/// <summary>Файл, сохранённый в видео-хранилище.</summary>
public sealed record StoredVideo(string FileName, long SizeBytes);

/// <summary>
/// Хранилище готовых файлов. Метод SaveAsync принимает делегат-писатель,
/// поэтому инфраструктура сама решает, куда писать (временный файл → атомарный rename).
/// </summary>
public interface IVideoStorage
{
    /// <summary>Сохраняет файл {jobId}.{extension} и возвращает его имя и размер.</summary>
    Task<StoredVideo> SaveAsync(
        Guid jobId,
        string extension,
        Func<Stream, Task> writeAsync,
        CancellationToken cancellationToken = default);

    /// <summary>Открывает файл на чтение; null — файл не найден.</summary>
    Stream? OpenRead(string fileName);

    /// <summary>Удаляет файл; true — файл существовал и удалён.</summary>
    bool Delete(string fileName);

    /// <summary>Проверяет, что хранилище доступно на запись.</summary>
    Task<bool> IsWritableAsync(CancellationToken cancellationToken = default);
}

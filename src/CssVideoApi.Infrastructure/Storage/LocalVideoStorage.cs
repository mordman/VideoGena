using CssVideoApi.Application.Abstractions;
using CssVideoApi.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Storage;

/// <summary>
/// Локальное файловое хранилище видео: {Root}/{jobId}.{ext}.
/// Запись атомарна: сначала временный файл, затем rename.
/// </summary>
public sealed class LocalVideoStorage(IOptions<StorageOptions> options) : IVideoStorage
{
    private readonly string _root = InitializeRoot(options.Value.Root);

    private static string InitializeRoot(string configuredRoot)
    {
        var root = Path.GetFullPath(configuredRoot);
        Directory.CreateDirectory(root);
        return root;
    }

    public async Task<StoredVideo> SaveAsync(
        Guid jobId,
        string extension,
        Func<Stream, Task> writeAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writeAsync);
        ArgumentException.ThrowIfNullOrWhiteSpace(extension);

        var fileName = $"{jobId}.{extension}";
        var finalPath = Path.Combine(_root, fileName);
        var tempPath = finalPath + ".tmp";

        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await writeAsync(stream);
            }

            File.Move(tempPath, finalPath, overwrite: true);
            var size = new FileInfo(finalPath).Length;
            return new StoredVideo(fileName, size);
        }
        finally
        {
            TryDelete(tempPath);
        }
    }

    public Stream? OpenRead(string fileName)
    {
        var path = Path.Combine(_root, Path.GetFileName(fileName));
        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true)
            : null;
    }

    public bool Delete(string fileName)
    {
        var path = Path.Combine(_root, Path.GetFileName(fileName));
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            File.Delete(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
    }

    public async Task<bool> IsWritableAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var probe = Path.Combine(_root, $".probe-{Guid.NewGuid():N}");
            await File.WriteAllTextAsync(probe, "probe", cancellationToken);
            File.Delete(probe);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Временный файл не удалось удалить — не критично.
        }
    }
}

using CssVideoApi.Infrastructure.Options;
using CssVideoApi.Infrastructure.Storage;
using Microsoft.Extensions.Options;

namespace CssVideoApi.Infrastructure.Tests;

public class LocalVideoStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"cssvideo-tests-{Guid.NewGuid():N}");
    private readonly LocalVideoStorage _storage;

    public LocalVideoStorageTests()
    {
        _storage = new LocalVideoStorage(Microsoft.Extensions.Options.Options.Create(new StorageOptions { Root = _root }));
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_WritesFileAtomically()
    {
        var jobId = Guid.NewGuid();

        var stored = await _storage.SaveAsync(jobId, "mp4", async stream =>
        {
            stream.WriteByte(1);
            stream.WriteByte(2);
            await stream.FlushAsync();
        });

        Assert.Equal($"{jobId}.mp4", stored.FileName);
        Assert.Equal(2, stored.SizeBytes);
        Assert.True(File.Exists(Path.Combine(_root, $"{jobId}.mp4")));
        // Временного файла не осталось.
        Assert.False(File.Exists(Path.Combine(_root, $"{jobId}.mp4.tmp")));
    }

    [Fact]
    public async Task OpenRead_ReturnsContent()
    {
        var jobId = Guid.NewGuid();
        await _storage.SaveAsync(jobId, "webm", stream =>
        {
            stream.WriteByte((byte)'9');
            return Task.CompletedTask;
        });

        await using var stream = _storage.OpenRead($"{jobId}.webm");
        using var reader = new StreamReader(stream!);

        Assert.Equal("9", reader.ReadToEnd());
    }

    [Fact]
    public void OpenRead_UnknownFile_ReturnsNull()
    {
        Assert.Null(_storage.OpenRead("нет-такого.mp4"));
    }

    [Fact]
    public async Task Delete_RemovesAndReports()
    {
        var jobId = Guid.NewGuid();
        await _storage.SaveAsync(jobId, "gif", stream =>
        {
            stream.WriteByte(1);
            return Task.CompletedTask;
        });

        Assert.True(_storage.Delete($"{jobId}.gif"));
        Assert.False(_storage.Delete($"{jobId}.gif"));
        Assert.Null(_storage.OpenRead($"{jobId}.gif"));
    }

    [Fact]
    public async Task Delete_IgnoresDirectoryTraversal()
    {
        // Имя файла обрезается до базового имени — «../» не покидает хранилище.
        Assert.False(_storage.Delete("../../etc/passwd"));
    }

    [Fact]
    public async Task IsWritable_TrueForTempRoot()
    {
        Assert.True(await _storage.IsWritableAsync());
    }

    [Fact]
    public async Task SaveAsync_WriterThrows_TempFileRemoved()
    {
        var jobId = Guid.NewGuid();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _storage.SaveAsync(jobId, "mp4", _ => throw new InvalidOperationException("падение")));

        Assert.False(File.Exists(Path.Combine(_root, $"{jobId}.mp4")));
        Assert.False(File.Exists(Path.Combine(_root, $"{jobId}.mp4.tmp")));
    }
}

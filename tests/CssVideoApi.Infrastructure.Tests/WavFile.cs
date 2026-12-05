namespace CssVideoApi.Infrastructure.Tests;

/// <summary>
/// Синтез WAV-файла (PCM 8 кГц, моно, 16 бит) заданной длительности —
/// для интеграционных тестов звука без внешних файлов.
/// </summary>
internal static class WavFile
{
    public static byte[] Sine(double seconds, int frequencyHz = 440, int sampleRate = 8000)
    {
        var sampleCount = (int)(seconds * sampleRate);
        var dataLength = sampleCount * 2; // 16 бит = 2 байта на сэмпл

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        // RIFF-заголовок.
        writer.Write("RIFF"u8);
        writer.Write(36 + dataLength);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);           // размер fmt-чанка
        writer.Write((short)1);    // PCM
        writer.Write((short)1);    // моно
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);  // байт/с
        writer.Write((short)2);     // блок
        writer.Write((short)16);    // бит на сэмпл
        writer.Write("data"u8);
        writer.Write(dataLength);

        for (var i = 0; i < sampleCount; i++)
        {
            var value = Math.Sin(2 * Math.PI * frequencyHz * i / sampleRate) * 0.3 * short.MaxValue;
            writer.Write((short)value);
        }

        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Ищет ffprobe в PATH; null — не установлен (тесты пропускаются).</summary>
    public static string? FindFfprobe()
    {
        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var candidate = Path.Combine(dir, "ffprobe");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}

using System.IO;
using System.Text.Json;

namespace NeteaseLyric.Services;

/// <summary>歌词缓存：<c>%LOCALAPPDATA%\NeteaseLyric\lyrics\{songId}.json</c>，按歌曲 ID 命中。</summary>
public sealed class LyricCache
{
    private static readonly string CacheDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NeteaseLyric",
        "lyrics");

    public LyricResult? TryRead(string songId)
    {
        var path = PathFor(songId);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;

            var lrc = root.TryGetProperty("lrc", out var l) ? l.GetString() : null;
            if (string.IsNullOrWhiteSpace(lrc))
            {
                return null;
            }

            var translation = root.TryGetProperty("translation", out var t) ? t.GetString() : null;
            var source = root.TryGetProperty("source", out var s) ? s.GetString() ?? "cache" : "cache";
            return new LyricResult(lrc, translation, source);
        }
        catch (Exception ex)
        {
            CrashLog.Info($"读歌词缓存失败({songId}): {ex.Message}");
            return null;
        }
    }

    public void Write(string songId, LyricResult result)
    {
        try
        {
            Directory.CreateDirectory(CacheDir);
            var payload = new
            {
                songId,
                lrc = result.Lrc,
                translation = result.Translation,
                source = result.Source,
                fetchedAt = DateTimeOffset.Now,
            };

            File.WriteAllText(PathFor(songId), JsonSerializer.Serialize(payload));
        }
        catch (Exception ex)
        {
            CrashLog.Info($"写歌词缓存失败({songId}): {ex.Message}");
        }
    }

    private static string PathFor(string songId)
    {
        var safe = string.Concat(songId.Where(char.IsLetterOrDigit));
        return Path.Combine(CacheDir, $"{safe}.json");
    }
}

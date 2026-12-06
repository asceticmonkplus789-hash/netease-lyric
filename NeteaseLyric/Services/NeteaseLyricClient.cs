using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace NeteaseLyric.Services;

/// <summary>一次歌词拉取的结果。</summary>
/// <param name="Lrc">逐行 LRC 原文。</param>
/// <param name="Translation">翻译（当前只存不用）。</param>
/// <param name="Source">来源标识：weapi / legacy。</param>
public sealed record LyricResult(string Lrc, string? Translation, string Source);

/// <summary>
/// 网易云歌词接口：weapi 为主源，免登录轻量端点作降级。
/// 只取当前播放歌曲的歌词用于本地显示，不缓存到外部分发。
/// </summary>
public sealed class NeteaseLyricClient
{
    private static readonly HttpClient Http = CreateHttpClient();

    private const string WeapiUrl = "https://music.163.com/weapi/song/lyric?csrf_token=";
    private const string LegacyUrl = "https://music.163.com/api/song/lyric?id={0}&lv=-1&kv=-1&tv=-1";

    /// <summary>拉取歌词；两个源都拿不到时返回 null。</summary>
    public async Task<LyricResult?> FetchAsync(string songId, CancellationToken cancellationToken)
    {
        var byWeapi = await TryWeapiAsync(songId, cancellationToken);
        if (byWeapi is not null)
        {
            return byWeapi;
        }

        CrashLog.Info($"weapi 取词失败，尝试降级端点: songId={songId}");
        return await TryLegacyAsync(songId, cancellationToken);
    }

    /// <summary>weapi 偶发返回空响应，重试一次再降级。</summary>
    private static async Task<LyricResult?> TryWeapiAsync(string songId, CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            var result = await TryWeapiOnceAsync(songId, cancellationToken);
            if (result is not null)
            {
                return result;
            }

            if (attempt == 1)
            {
                await Task.Delay(400, cancellationToken);
            }
        }

        return null;
    }

    private static async Task<LyricResult?> TryWeapiOnceAsync(string songId, CancellationToken cancellationToken)
    {
        try
        {
            var form = WeapiCrypto.Encrypt(new { id = songId, lv = -1, tv = -1, csrf_token = string.Empty });
            using var content = new FormUrlEncodedContent(form);
            using var response = await Http.PostAsync(WeapiUrl, content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                CrashLog.Info($"weapi HTTP {(int)response.StatusCode}");
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = Parse(json, "weapi");
            if (result is null)
            {
                CrashLog.Info(
                    $"weapi 无歌词 | status={(int)response.StatusCode} type={response.Content.Headers.ContentType} len={json.Length} head={Head(json)}");
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            CrashLog.Info("weapi 异常: " + ex.Message);
            return null;
        }
    }

    private static async Task<LyricResult?> TryLegacyAsync(string songId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await Http.GetAsync(string.Format(LegacyUrl, songId), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            return Parse(json, "legacy");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            CrashLog.Info("legacy 异常: " + ex.Message);
            return null;
        }
    }

    private static LyricResult? Parse(string json, string source)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number &&
                code.GetInt32() != 200)
            {
                CrashLog.Info($"{source} 返回 code={code.GetInt32()}");
                return null;
            }

            var lrc = ReadNested(root, "lrc", "lyric");
            if (string.IsNullOrWhiteSpace(lrc))
            {
                return null;
            }

            var translation = ReadNested(root, "tlyric", "lyric");
            return new LyricResult(lrc, string.IsNullOrWhiteSpace(translation) ? null : translation, source);
        }
        catch (Exception ex)
        {
            CrashLog.Info($"{source} 解析失败: {ex.Message}");
            return null;
        }
    }

    private static string? ReadNested(JsonElement root, string objectName, string propertyName)
    {
        if (!root.TryGetProperty(objectName, out var obj) || obj.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return obj.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static string Head(string text) =>
        text.Length <= 200 ? text : text[..200];

    private static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
        };

        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(8) };
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/115.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.Referrer = new Uri("https://music.163.com/");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Origin", "https://music.163.com");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", "os=pc; appver=2.10.13");
        return client;
    }
}

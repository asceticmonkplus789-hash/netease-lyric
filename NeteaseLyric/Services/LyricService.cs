namespace NeteaseLyric.Services;

/// <summary>歌词获取编排：本地缓存 → 网易云接口（weapi → 降级端点）。</summary>
public sealed class LyricService
{
    private readonly NeteaseLyricClient _client = new();
    private readonly LyricCache _cache = new();

    public async Task<LyricResult?> GetAsync(string songId, CancellationToken cancellationToken)
    {
        var cached = _cache.TryRead(songId);
        if (cached is not null)
        {
            CrashLog.Info($"歌词命中缓存: {songId}");
            return cached;
        }

        var fetched = await _client.FetchAsync(songId, cancellationToken);
        if (fetched is not null)
        {
            _cache.Write(songId, fetched);
            CrashLog.Info($"歌词已缓存: {songId}（{fetched.Source}，{fetched.Lrc.Length} 字符）");
        }
        else
        {
            CrashLog.Info($"歌词获取失败: {songId}");
        }

        return fetched;
    }
}

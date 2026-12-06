namespace NeteaseLyric.Services;

/// <summary>
/// 歌词校准：实际取词位置 = 播放位置 + 全局偏移 + 单曲偏移。
/// 偏移为正表示歌词提前（下一句更早出现），用于修正歌词慢于声音的情况。
/// </summary>
public sealed class CalibrationService
{
    private readonly SettingsService _settings;

    public CalibrationService(SettingsService settings)
    {
        _settings = settings;
    }

    public int GlobalOffsetMs => _settings.Current.GlobalOffsetMs;

    /// <summary>某首歌的总偏移（全局 + 单曲）。</summary>
    public int GetOffsetMs(string? songId)
    {
        var total = _settings.Current.GlobalOffsetMs;

        if (!string.IsNullOrEmpty(songId) &&
            _settings.Current.SongOffsets.TryGetValue(songId, out var songOffset))
        {
            total += songOffset;
        }

        return total;
    }

    /// <summary>调整当前歌曲的单曲偏移，返回调整后的总偏移。</summary>
    public int AddSongOffset(string? songId, int deltaMs)
    {
        if (string.IsNullOrEmpty(songId))
        {
            return AddGlobalOffset(deltaMs);
        }

        var offsets = _settings.Current.SongOffsets;
        offsets.TryGetValue(songId, out var current);
        var next = current + deltaMs;

        if (next == 0)
        {
            offsets.Remove(songId);
        }
        else
        {
            offsets[songId] = next;
        }

        _settings.SaveSoon();
        return _settings.Current.GlobalOffsetMs + next;
    }

    public int AddGlobalOffset(int deltaMs)
    {
        _settings.Current.GlobalOffsetMs += deltaMs;
        _settings.SaveSoon();
        return _settings.Current.GlobalOffsetMs;
    }

    /// <summary>清掉当前歌曲的单曲偏移（只留全局）。</summary>
    public void ResetSongOffset(string? songId)
    {
        if (string.IsNullOrEmpty(songId))
        {
            return;
        }

        if (_settings.Current.SongOffsets.Remove(songId))
        {
            _settings.SaveSoon();
        }
    }
}

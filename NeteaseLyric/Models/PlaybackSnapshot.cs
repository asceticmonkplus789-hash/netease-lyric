namespace NeteaseLyric.Models;

/// <summary>一首歌的基本信息（来自播放端，不是歌词文件）。</summary>
/// <param name="Cover">封面图原始字节（JPEG/PNG），没有时为 null。</param>
public sealed record TrackInfo(
    string Title,
    string Artist,
    string? Album = null,
    TimeSpan? Duration = null,
    string? SongId = null,
    byte[]? Cover = null)
{
    public static TrackInfo Empty { get; } = new(string.Empty, string.Empty);
}

/// <summary>某一时刻的播放快照：歌 + 播放位置 + 是否在播。</summary>
public sealed record PlaybackSnapshot(TrackInfo Track, TimeSpan Position, bool IsPlaying);

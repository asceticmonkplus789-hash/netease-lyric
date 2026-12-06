namespace NeteaseLyric.Models;

/// <summary>一条歌词：时间点 + 文本。</summary>
public sealed record LyricLine(TimeSpan Time, string Text);

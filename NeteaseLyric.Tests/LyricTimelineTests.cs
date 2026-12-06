using NeteaseLyric.Models;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public class LyricTimelineTests
{
    private static IReadOnlyList<LyricLine> Lines(params int[] seconds) =>
        seconds.Select(s => new LyricLine(TimeSpan.FromSeconds(s), $"{s}s")).ToList();

    [Fact]
    public void 还没到第一句返回负一()
    {
        var lines = Lines(10, 20, 30);

        Assert.Equal(-1, LyricTimeline.FindIndex(lines, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void 正好落在时间点上取该句()
    {
        var lines = Lines(10, 20, 30);

        Assert.Equal(1, LyricTimeline.FindIndex(lines, TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void 两句之间取前一句()
    {
        var lines = Lines(10, 20, 30);

        Assert.Equal(1, LyricTimeline.FindIndex(lines, TimeSpan.FromMilliseconds(25999)));
    }

    [Fact]
    public void 超过最后一句取最后一句()
    {
        var lines = Lines(10, 20, 30);

        Assert.Equal(2, LyricTimeline.FindIndex(lines, TimeSpan.FromMinutes(10)));
    }

    [Fact]
    public void 空歌词表返回负一()
    {
        Assert.Equal(-1, LyricTimeline.FindIndex(Array.Empty<LyricLine>(), TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void 过滤空文本行()
    {
        var lines = new List<LyricLine>
        {
            new(TimeSpan.FromSeconds(1), "一句"),
            new(TimeSpan.FromSeconds(2), string.Empty),
            new(TimeSpan.FromSeconds(3), "   "),
            new(TimeSpan.FromSeconds(4), "又一句"),
        };

        var filtered = LyricTimeline.RemoveBlankLines(lines);

        Assert.Equal(2, filtered.Count);
        Assert.Equal("一句", filtered[0].Text);
        Assert.Equal("又一句", filtered[1].Text);
    }
}

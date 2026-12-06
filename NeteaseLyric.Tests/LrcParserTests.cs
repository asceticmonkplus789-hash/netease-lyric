using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public class LrcParserTests
{
    [Fact]
    public void 解析基本时间戳与文本()
    {
        var document = LrcParser.Parse("""
            [00:12.34]第一句
            [00:15.00]第二句
            """);

        Assert.Equal(2, document.Lines.Count);
        Assert.Equal(TimeSpan.FromMilliseconds(12340), document.Lines[0].Time);
        Assert.Equal("第一句", document.Lines[0].Text);
        Assert.Equal(TimeSpan.FromMilliseconds(15000), document.Lines[1].Time);
    }

    [Fact]
    public void 同一行多个时间标签展开成多行()
    {
        var document = LrcParser.Parse("[00:10.00][00:20.00]重复的一句");

        Assert.Equal(2, document.Lines.Count);
        Assert.All(document.Lines, line => Assert.Equal("重复的一句", line.Text));
        Assert.Equal(TimeSpan.FromSeconds(10), document.Lines[0].Time);
        Assert.Equal(TimeSpan.FromSeconds(20), document.Lines[1].Time);
    }

    [Theory]
    [InlineData("[00:01.5]x", 1500)]
    [InlineData("[00:01.50]x", 1500)]
    [InlineData("[00:01.500]x", 1500)]
    [InlineData("[00:01.05]x", 1050)]
    [InlineData("[00:01]x", 1000)]
    public void 毫秒位数不同也换算正确(string lrc, int expectedMs)
    {
        var document = LrcParser.Parse(lrc);

        Assert.Single(document.Lines);
        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), document.Lines[0].Time);
    }

    [Fact]
    public void 读取整曲偏移标签且不把它当歌词()
    {
        var document = LrcParser.Parse("""
            [offset:-500]
            [00:01.00]一句
            """);

        Assert.Equal(-500, document.OffsetMs);
        Assert.Single(document.Lines);
    }

    [Fact]
    public void 输入乱序时输出按时间升序()
    {
        var document = LrcParser.Parse("""
            [00:30.00]第三句
            [00:10.00]第一句
            [00:20.00]第二句
            """);

        Assert.Equal(
            new[] { "第一句", "第二句", "第三句" },
            document.Lines.Select(line => line.Text).ToArray());
    }

    [Fact]
    public void 元数据行与空行被跳过()
    {
        var document = LrcParser.Parse("""
            [ar:陈奕迅]
            [ti:无人之境]

            [00:05.00]真正的歌词
            """);

        Assert.Single(document.Lines);
        Assert.Equal("真正的歌词", document.Lines[0].Text);
    }

    [Fact]
    public void 只有时间戳的空文本行会保留_由上层决定是否过滤()
    {
        // 解析器保留原始行，过滤在 LyricTimeline.RemoveBlankLines 里做
        var document = LrcParser.Parse("""
            [00:01.00]一句
            [00:03.00]
            [00:05.00]又一句
            """);

        Assert.Equal(3, document.Lines.Count);
        Assert.Equal(string.Empty, document.Lines[1].Text);
    }

    [Fact]
    public void 空字符串输入返回空结果()
    {
        var document = LrcParser.Parse(string.Empty);

        Assert.Empty(document.Lines);
        Assert.Equal(0, document.OffsetMs);
    }
}

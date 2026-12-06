using System.Text.Json;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public sealed class TypographySettingsTests
{
    [Fact]
    public void 旧设置缺少排版字段时使用默认值()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"WindowWidth":600,"TransparentBackground":true}""");

        Assert.NotNull(settings);
        Assert.Equal(600, settings.WindowWidth);
        Assert.True(settings.TransparentBackground);
        Assert.Equal("MiSans", settings.FontFamilyName);
        Assert.Equal(28, settings.LyricFontSize);
        Assert.Equal(20, settings.TitleFontSize);
    }

    [Fact]
    public void 字体和基础字号可随设置重新加载()
    {
        var settings = new AppSettings { FontFamilyName = "Microsoft YaHei UI", LyricFontSize = 48, TitleFontSize = 12 };

        var reloaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings));

        Assert.NotNull(reloaded);
        Assert.Equal(settings.FontFamilyName, reloaded.FontFamilyName);
        Assert.Equal(settings.LyricFontSize, reloaded.LyricFontSize);
        Assert.Equal(settings.TitleFontSize, reloaded.TitleFontSize);
    }
}

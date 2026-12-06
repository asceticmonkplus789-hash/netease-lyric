using System.Text.Json;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public sealed class AlbumBackgroundSettingsTests
{
    [Fact]
    public void 旧配置默认保留原背景()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"BackgroundColor":"#FF202020"}""");

        Assert.NotNull(settings);
        Assert.False(settings.UseAlbumCoverBackground);
        Assert.Equal("#FF202020", settings.BackgroundColor);
    }

    [Fact]
    public void 封面背景和透明模式可以分别保存()
    {
        var settings = new AppSettings { UseAlbumCoverBackground = true, TransparentBackground = true };
        var reloaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings));

        Assert.NotNull(reloaded);
        Assert.True(reloaded.UseAlbumCoverBackground);
        Assert.True(reloaded.TransparentBackground);
    }
}

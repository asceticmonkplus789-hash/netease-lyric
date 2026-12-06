using System.Text.Json;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public sealed class PositionLockSettingsTests
{
    [Fact]
    public void 旧设置默认允许拖动和缩放()
    {
        var settings = JsonSerializer.Deserialize<AppSettings>("""{"WindowWidth":600,"WindowHeight":300}""");

        Assert.NotNull(settings);
        Assert.False(settings.PositionLocked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void 位置锁定状态与窗口尺寸一起保存(bool locked)
    {
        var settings = new AppSettings { PositionLocked = locked, WindowWidth = 600, WindowHeight = 320 };
        var reloaded = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings));

        Assert.NotNull(reloaded);
        Assert.Equal(locked, reloaded.PositionLocked);
        Assert.Equal(settings.WindowWidth, reloaded.WindowWidth);
        Assert.Equal(settings.WindowHeight, reloaded.WindowHeight);
    }
}

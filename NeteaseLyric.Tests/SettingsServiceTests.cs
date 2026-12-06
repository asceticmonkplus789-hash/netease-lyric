using System.IO;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _folder;

    public SettingsServiceTests()
    {
        _folder = TestFolders.Create();
    }

    [Fact]
    public void 首次启动使用默认值()
    {
        using var settings = new SettingsService(_folder);

        Assert.Equal(0.55, settings.Current.BackgroundOpacity);
        Assert.True(settings.Current.Topmost);
        Assert.False(settings.Current.TransparentBackground);
        Assert.False(settings.Current.AutoStart);
        Assert.Empty(settings.Current.SongOffsets);
        Assert.Null(settings.Current.WindowLeft);
    }

    [Fact]
    public void 保存后重新加载能读回同样的值()
    {
        using (var settings = new SettingsService(_folder))
        {
            settings.Current.TransparentBackground = true;
            settings.Current.BackgroundColor = "#FF202020";
            settings.Current.GlobalOffsetMs = -150;
            settings.Current.SongOffsets["42"] = 300;
            settings.Current.WindowLeft = 100;
            settings.Current.WindowTop = 200;
            settings.SaveNow();
        }

        using var reloaded = new SettingsService(_folder);

        Assert.True(reloaded.Current.TransparentBackground);
        Assert.Equal("#FF202020", reloaded.Current.BackgroundColor);
        Assert.Equal(-150, reloaded.Current.GlobalOffsetMs);
        Assert.Equal(300, reloaded.Current.SongOffsets["42"]);
        Assert.Equal(100, reloaded.Current.WindowLeft);
        Assert.Equal(200, reloaded.Current.WindowTop);
    }

    [Fact]
    public void 写盘会在目录不存在时自动创建()
    {
        var nested = Path.Combine(_folder, "deep", "nested");

        using (var settings = new SettingsService(nested))
        {
            settings.SaveNow();
        }

        Assert.True(File.Exists(Path.Combine(nested, "settings.json")));
    }

    public void Dispose()
    {
        TestFolders.TryDelete(_folder);
    }
}


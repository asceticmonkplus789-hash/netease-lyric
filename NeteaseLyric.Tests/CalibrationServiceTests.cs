using System.IO;
using NeteaseLyric.Services;
using Xunit;

namespace NeteaseLyric.Tests;

public sealed class CalibrationServiceTests : IDisposable
{
    private readonly string _folder;
    private readonly SettingsService _settings;
    private readonly CalibrationService _calibration;

    public CalibrationServiceTests()
    {
        _folder = TestFolders.Create();
        _settings = new SettingsService(_folder);
        _calibration = new CalibrationService(_settings);
    }

    [Fact]
    public void 没有偏移时返回零()
    {
        Assert.Equal(0, _calibration.GetOffsetMs("123"));
    }

    [Fact]
    public void 总偏移等于全局加单曲()
    {
        _calibration.AddGlobalOffset(300);
        _calibration.AddSongOffset("123", -200);

        Assert.Equal(300, _calibration.GetOffsetMs("其他歌"));
        Assert.Equal(100, _calibration.GetOffsetMs("123"));
    }

    [Fact]
    public void 单曲偏移调回零时删除该项()
    {
        _calibration.AddSongOffset("123", 500);
        Assert.Equal(500, _settings.Current.SongOffsets["123"]);

        _calibration.AddSongOffset("123", -500);

        Assert.False(_settings.Current.SongOffsets.ContainsKey("123"));
        Assert.Equal(0, _calibration.GetOffsetMs("123"));
    }

    [Fact]
    public void 没有歌曲ID时退化为全局偏移()
    {
        var result = _calibration.AddSongOffset(null, 200);

        Assert.Equal(200, result);
        Assert.Equal(200, _settings.Current.GlobalOffsetMs);
        Assert.Empty(_settings.Current.SongOffsets);
    }

    [Fact]
    public void 重置单曲偏移只清当前曲()
    {
        _calibration.AddGlobalOffset(100);
        _calibration.AddSongOffset("123", 400);
        _calibration.AddSongOffset("456", -300);

        _calibration.ResetSongOffset("123");

        Assert.Equal(100, _calibration.GetOffsetMs("123"));
        Assert.Equal(-200, _calibration.GetOffsetMs("456"));
    }

    [Fact]
    public void 偏移随时间持久化到磁盘()
    {
        _calibration.AddSongOffset("789", -250);
        _settings.SaveNow();

        using var reloaded = new SettingsService(_folder);
        var calibration = new CalibrationService(reloaded);

        Assert.Equal(-250, calibration.GetOffsetMs("789"));
    }

    public void Dispose()
    {
        _settings.Dispose();
        TestFolders.TryDelete(_folder);
    }
}


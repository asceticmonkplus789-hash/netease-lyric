using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace NeteaseLyric.Services;

/// <summary>配置读写：启动时加载，改动后延时合并写入，退出时立即落盘。</summary>
public sealed class SettingsService : IDisposable
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NeteaseLyric");

    private static readonly string FilePath = Path.Combine(Folder, "settings.json");

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly DispatcherTimer _saveTimer;
    private bool _disposed;

    public SettingsService()
    {
        Current = Load();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveNow();
        };
    }

    public AppSettings Current { get; }

    /// <summary>延时保存：滑块连续拖动时不会每帧写盘。</summary>
    public void SaveSoon()
    {
        if (_disposed)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, SerializerOptions));
        }
        catch (Exception ex)
        {
            CrashLog.Info("保存设置失败: " + ex.Message);
        }
    }

    private static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }

            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception ex)
        {
            CrashLog.Info("读取设置失败，使用默认值: " + ex.Message);
            return new AppSettings();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _saveTimer.Stop();
        SaveNow();
    }
}

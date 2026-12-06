using System.IO;
using System.Text.Json;
using System.Windows.Threading;

namespace NeteaseLyric.Services;

/// <summary>配置读写：启动时加载，改动后延时合并写入，退出时立即落盘。</summary>
public sealed class SettingsService : IDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _folder;
    private readonly string _filePath;
    private readonly DispatcherTimer _saveTimer;
    private bool _disposed;

    /// <summary>使用默认目录 <c>%LOCALAPPDATA%\NeteaseLyric</c>。</summary>
    public SettingsService()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NeteaseLyric"))
    {
    }

    /// <summary>指定配置目录（测试用，避免碰用户真实配置）。</summary>
    public SettingsService(string folder)
    {
        _folder = folder;
        _filePath = Path.Combine(folder, "settings.json");
        Current = Load();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveNow();
        };
    }

    public string FilePath => _filePath;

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
            Directory.CreateDirectory(_folder);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(Current, SerializerOptions));
        }
        catch (Exception ex)
        {
            CrashLog.Info("保存设置失败: " + ex.Message);
        }
    }

    private AppSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return new AppSettings();
            }

            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath)) ?? new AppSettings();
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

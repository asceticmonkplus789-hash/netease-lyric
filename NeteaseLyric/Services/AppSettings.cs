namespace NeteaseLyric.Services;

/// <summary>持久化到 <c>%LOCALAPPDATA%\NeteaseLyric\settings.json</c> 的配置。</summary>
public sealed class AppSettings
{
    /// <summary>背景不透明度（0~1），透明模式下不生效。</summary>
    public double BackgroundOpacity { get; set; } = 0.55;

    /// <summary>透明背景：只留文字，不画底板。</summary>
    public bool TransparentBackground { get; set; }

    /// <summary>背景颜色，形如 #FF121216。</summary>
    public string BackgroundColor { get; set; } = "#FF121216";

    /// <summary>窗口是否始终置顶；false 表示只贴在桌面上（会被普通窗口遮挡）。</summary>
    public bool Topmost { get; set; } = true;

    /// <summary>是否随 Windows 登录自动启动。</summary>
    public bool AutoStart { get; set; }

    /// <summary>全局歌词偏移（毫秒，正数=歌词提前）。</summary>
    public int GlobalOffsetMs { get; set; }

    /// <summary>按歌曲 ID 记录的单曲偏移（毫秒）。</summary>
    public Dictionary<string, int> SongOffsets { get; set; } = new();

    /// <summary>上次窗口位置（物理像素），null 表示没记录过。</summary>
    public double? WindowLeft { get; set; }

    public double? WindowTop { get; set; }

    public double? WindowWidth { get; set; }

    public double? WindowHeight { get; set; }
}

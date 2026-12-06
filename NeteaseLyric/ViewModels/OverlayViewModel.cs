using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NeteaseLyric.Models;
using NeteaseLyric.Providers;
using NeteaseLyric.Services;

namespace NeteaseLyric.ViewModels;

/// <summary>
/// 桌面歌词窗口的视图模型。
/// 播放位置与歌曲信息来自 <see cref="IPlaybackProvider"/>（SMTC 或演示源），
/// 歌词按歌曲 ID 从网易云接口获取并本地缓存，界面只渲染「上一句 / 当前句 / 下一句」。
/// 校准与外观配置通过 <see cref="SettingsService"/> 持久化。
/// </summary>
public partial class OverlayViewModel : ObservableObject, IDisposable
{
    private const string DemoStatus = "演示模式 · 本地示例歌词";
    private const string SmtcStatus = "SMTC · 网易云";
    private const int NudgeStepMs = 500;

    private readonly IPlaybackProvider _smtcProvider;
    private readonly IPlaybackProvider _demoProvider;
    private readonly LyricService _lyricService;
    private readonly SettingsService _settings;
    private readonly CalibrationService _calibration;
    private readonly DispatcherTimer _hintTimer;

    private IPlaybackProvider _provider;
    private IReadOnlyList<LyricLine> _lines = Array.Empty<LyricLine>();
    private CancellationTokenSource? _lyricCts;
    private string? _currentSongId;
    private TimeSpan _lastPosition;
    private byte[]? _lastCoverBytes;
    private string? _baseStatus;
    private bool _disposed;

    [ObservableProperty] private int currentIndex = -1;
    [ObservableProperty] private string prevLine = string.Empty;
    [ObservableProperty] private string currentLine = string.Empty;
    [ObservableProperty] private string nextLine = string.Empty;

    [ObservableProperty] private string songTitle = string.Empty;
    [ObservableProperty] private string artist = string.Empty;
    [ObservableProperty] private ImageSource? cover;
    [ObservableProperty] private bool isPlaying;
    [ObservableProperty] private string playPauseGlyph = "▶";
    [ObservableProperty] private string? statusText = "正在连接网易云…";
    [ObservableProperty] private string positionText = string.Empty;
    [ObservableProperty] private string noticeText = "正在连接播放源…";
    [ObservableProperty] private bool isDemoMode;
    [ObservableProperty] private string globalOffsetText = "0.0s";

    [ObservableProperty] private double backgroundOpacity;
    [ObservableProperty] private bool isTransparent;
    [ObservableProperty] private bool isTopmost;
    [ObservableProperty] private bool autoStart;
    [ObservableProperty] private Color backgroundColor;
    [ObservableProperty] private SolidColorBrush backgroundBrush = new(Color.FromRgb(18, 18, 22));

    [ObservableProperty] private double windowWidth;
    [ObservableProperty] private double windowHeight;

    public double? WindowLeft { get; private set; }

    public double? WindowTop { get; private set; }

    public IAsyncRelayCommand TogglePlayPauseCommand { get; }

    public IAsyncRelayCommand NextCommand { get; }

    public IAsyncRelayCommand PreviousCommand { get; }

    /// <summary>歌词提前 0.5 秒（只影响当前歌曲）。</summary>
    public IRelayCommand NudgeEarlierCommand { get; }

    /// <summary>歌词延后 0.5 秒（只影响当前歌曲）。</summary>
    public IRelayCommand NudgeLaterCommand { get; }

    public IRelayCommand ResetOffsetCommand { get; }

    public IRelayCommand NudgeGlobalEarlierCommand { get; }

    public IRelayCommand NudgeGlobalLaterCommand { get; }

    public OverlayViewModel(
        IPlaybackProvider smtcProvider,
        IPlaybackProvider demoProvider,
        LyricService lyricService,
        SettingsService settings,
        CalibrationService calibration)
    {
        _smtcProvider = smtcProvider;
        _demoProvider = demoProvider;
        _lyricService = lyricService;
        _settings = settings;
        _calibration = calibration;
        _provider = smtcProvider;

        // 从配置初始化外观（直接写字段，避免启动时就触发一轮保存）
        var stored = settings.Current;
        backgroundOpacity = stored.BackgroundOpacity;
        isTransparent = stored.TransparentBackground;
        isTopmost = stored.Topmost;
        autoStart = StartupService.IsEnabled();
        backgroundColor = ParseColor(stored.BackgroundColor);
        windowWidth = stored.WindowWidth ?? 560;
        windowHeight = stored.WindowHeight ?? 300;
        WindowLeft = stored.WindowLeft;
        WindowTop = stored.WindowTop;
        globalOffsetText = FormatOffset(_calibration.GlobalOffsetMs);
        RefreshBackground();

        TogglePlayPauseCommand = new AsyncRelayCommand(async () => await _provider.TryTogglePlayPauseAsync());
        NextCommand = new AsyncRelayCommand(async () => await _provider.TrySkipNextAsync());
        PreviousCommand = new AsyncRelayCommand(async () => await _provider.TrySkipPreviousAsync());
        NudgeEarlierCommand = new RelayCommand(() => Nudge(NudgeStepMs));
        NudgeLaterCommand = new RelayCommand(() => Nudge(-NudgeStepMs));
        ResetOffsetCommand = new RelayCommand(ResetOffset);
        NudgeGlobalEarlierCommand = new RelayCommand(() => NudgeGlobal(NudgeStepMs));
        NudgeGlobalLaterCommand = new RelayCommand(() => NudgeGlobal(-NudgeStepMs));

        _hintTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
        _hintTimer.Tick += (_, _) =>
        {
            _hintTimer.Stop();
            StatusText = _baseStatus ?? SmtcStatus;
        };

        _provider.SnapshotChanged += OnSnapshotChanged;
        _provider.StatusChanged += OnStatusChanged;

        _baseStatus = _provider.Status ?? SmtcStatus;
        StatusText = _baseStatus;
        LoadLyricsFor(_provider);
        _provider.Start();
    }

    partial void OnIsDemoModeChanged(bool value) => UseProvider(value ? _demoProvider : _smtcProvider);

    partial void OnBackgroundOpacityChanged(double value)
    {
        RefreshBackground();
        _settings.Current.BackgroundOpacity = value;
        _settings.SaveSoon();
    }

    partial void OnIsTransparentChanged(bool value)
    {
        RefreshBackground();
        _settings.Current.TransparentBackground = value;
        _settings.SaveSoon();
    }

    partial void OnBackgroundColorChanged(Color value)
    {
        RefreshBackground();
        _settings.Current.BackgroundColor = value.ToString();
        _settings.SaveSoon();
    }

    partial void OnIsTopmostChanged(bool value)
    {
        _settings.Current.Topmost = value;
        _settings.SaveSoon();
        CrashLog.Info(value ? "窗口层级：始终置顶" : "窗口层级：仅桌面（会被其他窗口遮挡）");
    }

    partial void OnAutoStartChanged(bool value)
    {
        if (StartupService.SetEnabled(value))
        {
            _settings.Current.AutoStart = value;
            _settings.SaveSoon();
        }
    }

    /// <summary>把颜色 + 不透明度合成为一个带 alpha 的画刷。</summary>
    private void RefreshBackground()
    {
        // 透明模式下不能真的用 alpha=0：分层窗口的透明像素不参与命中测试，
        // 会导致整个面板拖不动。留 1/255 既看不出来，又能接住鼠标。
        var alpha = IsTransparent ? (byte)1 : (byte)Math.Clamp(BackgroundOpacity * 255, 0, 255);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, BackgroundColor.R, BackgroundColor.G, BackgroundColor.B));
        brush.Freeze();
        BackgroundBrush = brush;
    }

    private void Nudge(int deltaMs)
    {
        var offset = _calibration.AddSongOffset(_currentSongId, deltaMs);
        ReapplyOffset();
        ShowHint($"单曲偏移 {FormatOffset(offset)}");
    }

    private void NudgeGlobal(int deltaMs)
    {
        var offset = _calibration.AddGlobalOffset(deltaMs);
        GlobalOffsetText = FormatOffset(offset);
        ReapplyOffset();
        ShowHint($"全局偏移 {FormatOffset(offset)}");
    }

    private void ResetOffset()
    {
        _calibration.ResetSongOffset(_currentSongId);
        ReapplyOffset();
        ShowHint("已清除本曲偏移");
    }

    private void ReapplyOffset()
    {
        if (_lines.Count > 0)
        {
            ApplyIndex(IndexOf(_lastPosition + CurrentOffset));
        }
    }

    private TimeSpan CurrentOffset =>
        TimeSpan.FromMilliseconds(_calibration.GetOffsetMs(_currentSongId));

    private void ShowHint(string text)
    {
        StatusText = $"{_baseStatus ?? SmtcStatus} · {text}";
        _hintTimer.Stop();
        _hintTimer.Start();
    }

    private static string FormatOffset(int milliseconds) =>
        (milliseconds / 1000.0).ToString("+0.0;-0.0;0.0") + "s";

    private static Color ParseColor(string value)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }
        catch
        {
            return Color.FromRgb(18, 18, 22);
        }
    }

    private void UseProvider(IPlaybackProvider provider)
    {
        if (ReferenceEquals(provider, _provider))
        {
            return;
        }

        _provider.SnapshotChanged -= OnSnapshotChanged;
        _provider.StatusChanged -= OnStatusChanged;

        _provider = provider;
        _provider.SnapshotChanged += OnSnapshotChanged;
        _provider.StatusChanged += OnStatusChanged;

        _baseStatus = IsDemoMode ? DemoStatus : _provider.Status ?? SmtcStatus;
        StatusText = _baseStatus;
        SongTitle = string.Empty;
        Artist = string.Empty;
        Cover = null;
        _lastCoverBytes = null;
        IsPlaying = false;
        PlayPauseGlyph = "▶";
        PositionText = string.Empty;
        _lastPosition = TimeSpan.Zero;
        CancelLyricLoad();
        LoadLyricsFor(provider);

        provider.Start();
    }

    private void LoadLyricsFor(IPlaybackProvider provider)
    {
        ClearLyrics();

        if (IsDemoMode)
        {
            _lines = LrcParser.Parse(DemoContent.Lrc).Lines;
            NoticeText = string.Empty;
            SongTitle = DemoContent.Title;
            Artist = DemoContent.Artist;
            ApplyIndex(IndexOf(TimeSpan.Zero));
            return;
        }

        NoticeText = "正在连接播放源…";
    }

    private void OnSnapshotChanged(object? sender, PlaybackSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            IsPlaying = false;
            PlayPauseGlyph = "▶";
            PositionText = string.Empty;
            ApplyIndex(-1);
            return;
        }

        SongTitle = snapshot.Track.Title;
        Artist = snapshot.Track.Artist;
        IsPlaying = snapshot.IsPlaying;
        PlayPauseGlyph = snapshot.IsPlaying ? "⏸" : "▶";
        PositionText = FormatPosition(snapshot);
        _lastPosition = snapshot.Position;
        UpdateCover(snapshot.Track.Cover);

        if (_lines.Count > 0)
        {
            ApplyIndex(IndexOf(snapshot.Position + CurrentOffset));
        }

        var songId = snapshot.Track.SongId;
        if (!IsDemoMode && !string.Equals(songId, _currentSongId, StringComparison.Ordinal))
        {
            StartLyricLoad(songId);
        }
    }

    private void UpdateCover(byte[]? bytes)
    {
        if (ReferenceEquals(bytes, _lastCoverBytes))
        {
            return;
        }

        _lastCoverBytes = bytes;
        Cover = CreateImage(bytes);
    }

    private static ImageSource? CreateImage(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            frame.Freeze();
            return frame;
        }
        catch (Exception ex)
        {
            CrashLog.Info("封面解码失败: " + ex.Message);
            return null;
        }
    }

    private void StartLyricLoad(string? songId)
    {
        CancelLyricLoad();
        _currentSongId = songId;
        GlobalOffsetText = FormatOffset(_calibration.GlobalOffsetMs);

        if (IsDemoMode)
        {
            return;
        }

        ClearLyrics();

        if (string.IsNullOrEmpty(songId))
        {
            NoticeText = "拿不到歌曲 ID（需要 InfLink-rs）";
            return;
        }

        NoticeText = "正在获取歌词…";
        _lyricCts = new CancellationTokenSource();
        _ = LoadLyricsAsync(songId, _lyricCts.Token);
    }

    private async Task LoadLyricsAsync(string songId, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _lyricService.GetAsync(songId, cancellationToken);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (result is null)
            {
                NoticeText = "这首歌没有找到歌词";
                return;
            }

            var document = LrcParser.Parse(result.Lrc);

            // LRC 里常有只有时间戳的空行（间奏），过滤掉让上一句继续显示
            var lines = document.Lines
                .Where(line => !string.IsNullOrWhiteSpace(line.Text))
                .ToList();

            if (lines.Count == 0)
            {
                NoticeText = "歌词解析为空";
                return;
            }

            _lines = lines;
            NoticeText = string.Empty;
            ApplyIndex(IndexOf(_lastPosition + CurrentOffset));
            CrashLog.Info($"歌词已应用: {_lines.Count} 行，当前行 {CurrentIndex}，偏移 {_calibration.GetOffsetMs(songId)}ms");
        }
        catch (OperationCanceledException)
        {
            // 切歌了，忽略
        }
        catch (Exception ex)
        {
            CrashLog.Info("歌词加载异常: " + ex);
            NoticeText = "歌词加载失败";
        }
    }

    private void ClearLyrics()
    {
        _lines = Array.Empty<LyricLine>();
        CurrentIndex = -1;
        PrevLine = string.Empty;
        CurrentLine = string.Empty;
        NextLine = string.Empty;
    }

    private void CancelLyricLoad()
    {
        _lyricCts?.Cancel();
        _lyricCts?.Dispose();
        _lyricCts = null;
        _currentSongId = null;
    }

    private static string FormatPosition(PlaybackSnapshot snapshot)
    {
        var position = snapshot.Position;
        var text = $"{(int)position.TotalMinutes:00}:{position.Seconds:00}";

        if (snapshot.Track.Duration is { } duration && duration > TimeSpan.Zero)
        {
            text += $" / {(int)duration.TotalMinutes:00}:{duration.Seconds:00}";
        }

        return text;
    }

    private void OnStatusChanged(object? sender, string? status)
    {
        _baseStatus = IsDemoMode ? DemoStatus : status ?? SmtcStatus;

        if (!_hintTimer.IsEnabled)
        {
            StatusText = _baseStatus;
        }
    }

    private int IndexOf(TimeSpan position)
    {
        var low = 0;
        var high = _lines.Count - 1;
        var result = -1;

        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (_lines[mid].Time <= position)
            {
                result = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return result;
    }

    private void ApplyIndex(int index)
    {
        if (index == CurrentIndex)
        {
            return;
        }

        CurrentIndex = index;

        PrevLine = index > 0 ? _lines[index - 1].Text : string.Empty;
        CurrentLine = index >= 0 && index < _lines.Count ? _lines[index].Text : string.Empty;
        NextLine = index + 1 < _lines.Count ? _lines[index + 1].Text : string.Empty;

        if (index < 0 && _lines.Count > 0)
        {
            // 还没到第一句：把第一句作为「下一句」提示出来
            NextLine = _lines[0].Text;
        }
    }

    /// <summary>窗口关闭时记录位置与大小。</summary>
    public void SaveWindowPlacement(double left, double top, double width, double height)
    {
        WindowLeft = left;
        WindowTop = top;
        WindowWidth = width;
        WindowHeight = height;

        _settings.Current.WindowLeft = left;
        _settings.Current.WindowTop = top;
        _settings.Current.WindowWidth = width;
        _settings.Current.WindowHeight = height;
        _settings.SaveNow();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _hintTimer.Stop();
        CancelLyricLoad();
        _provider.SnapshotChanged -= OnSnapshotChanged;
        _provider.StatusChanged -= OnStatusChanged;

        _smtcProvider.Dispose();
        _demoProvider.Dispose();
        _settings.Dispose();
    }
}

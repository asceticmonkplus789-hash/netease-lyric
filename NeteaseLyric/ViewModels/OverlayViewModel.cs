using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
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
    internal const double MinimumWindowWidth = 440;
    internal const double MinimumWindowHeight = 280;
    internal const double MaximumWindowWidth = 1200;
    internal const double MaximumWindowHeight = 720;
    private const double DefaultWindowWidth = 560;
    private const double DefaultWindowHeight = 300;
    private const string FallbackFontFamily = "Microsoft YaHei UI";
    private const string DemoStatus = "演示模式 · 本地示例歌词";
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
    private BitmapSource? _blurredCover;
    private string? _baseStatus;
    private string? _temporaryHint;
    private bool _disposed;
    private double _viewportWidth;
    private double _viewportHeight;

    [ObservableProperty] private int currentIndex = -1;
    [ObservableProperty] private string prevLine = string.Empty;
    [ObservableProperty] private string currentLine = string.Empty;
    [ObservableProperty] private string nextLine = string.Empty;

    [ObservableProperty] private string songTitle = string.Empty;
    [ObservableProperty] private string artist = string.Empty;
    [ObservableProperty] private ImageSource? cover;
    [ObservableProperty] private bool isPlaying;
    [ObservableProperty] private string? statusText;
    [ObservableProperty] private string positionText = string.Empty;
    [ObservableProperty] private string noticeText = "正在连接播放源…";
    [ObservableProperty] private bool isDemoMode;
    [ObservableProperty] private string globalOffsetText = "0.0s";

    [ObservableProperty] private double backgroundOpacity;
    [ObservableProperty] private bool isTransparent;
    [ObservableProperty] private bool useAlbumCoverBackground;
    [ObservableProperty] private bool isTopmost;
    [ObservableProperty] private bool isPositionLocked;
    [ObservableProperty] private bool autoStart;
    [ObservableProperty] private Color backgroundColor;
    [ObservableProperty] private Brush backgroundBrush = new SolidColorBrush(Color.FromRgb(18, 18, 22));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LyricsFontFamily))]
    private string fontFamilyName;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SurroundingLyricFontSize), nameof(SurroundingLyricLineHeight), nameof(LyricLineHeight), nameof(CurrentLyricHeight))]
    private double lyricFontSize;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TitleLineHeight), nameof(ArtistFontSize), nameof(ArtistLineHeight))]
    private double titleFontSize;

    [ObservableProperty] private double layoutScale = 1;
    [ObservableProperty] private double windowWidth;
    [ObservableProperty] private double windowHeight;

    public IReadOnlyList<string> SystemFontNames { get; } = Fonts.SystemFontFamilies
        .Select(font => font.Source)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
        .ToArray();

    public FontFamily LyricsFontFamily => new($"{FontFamilyName}, {FallbackFontFamily}, Global User Interface");

    public double SurroundingLyricFontSize => LyricFontSize * (18.0 / AppSettings.DefaultLyricFontSize);
    public double SurroundingLyricLineHeight => LineHeight(SurroundingLyricFontSize) + 2;
    public double LyricLineHeight => LineHeight(LyricFontSize);
    public double CurrentLyricHeight => 2 * LyricLineHeight;
    public double TitleLineHeight => LineHeight(TitleFontSize);
    public double ArtistFontSize => TitleFontSize * 0.8;
    public double ArtistLineHeight => LineHeight(ArtistFontSize);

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
        useAlbumCoverBackground = stored.UseAlbumCoverBackground;
        isTopmost = stored.Topmost;
        isPositionLocked = stored.PositionLocked;
        autoStart = StartupService.IsEnabled();
        backgroundColor = ParseColor(stored.BackgroundColor);
        fontFamilyName = ResolveFontFamily(stored.FontFamilyName);
        lyricFontSize = Math.Clamp(stored.LyricFontSize, AppSettings.MinimumLyricFontSize, AppSettings.MaximumLyricFontSize);
        titleFontSize = Math.Clamp(stored.TitleFontSize, AppSettings.MinimumTitleFontSize, AppSettings.MaximumTitleFontSize);
        windowWidth = Math.Clamp(stored.WindowWidth ?? DefaultWindowWidth, MinimumWindowWidth, MaximumWindowWidth);
        windowHeight = Math.Clamp(stored.WindowHeight ?? DefaultWindowHeight, MinimumWindowHeight, MaximumWindowHeight);
        UpdateViewport(windowWidth, windowHeight);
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
            _temporaryHint = null;
            RefreshStatusText();
        };

        _provider.SnapshotChanged += OnSnapshotChanged;
        _provider.StatusChanged += OnStatusChanged;

        OnStatusChanged(_provider, _provider.Status);
        LoadLyricsFor(_provider);
        _provider.Start();
    }

    partial void OnIsDemoModeChanged(bool value) => UseProvider(value ? _demoProvider : _smtcProvider);

    partial void OnFontFamilyNameChanged(string value)
    {
        _settings.Current.FontFamilyName = value;
        _settings.SaveSoon();
    }

    partial void OnLyricFontSizeChanged(double value)
    {
        _settings.Current.LyricFontSize = value;
        _settings.SaveSoon();
        RefreshLayoutScale();
    }

    partial void OnTitleFontSizeChanged(double value)
    {
        _settings.Current.TitleFontSize = value;
        _settings.SaveSoon();
        RefreshLayoutScale();
    }

    private string ResolveFontFamily(string? name) =>
        SystemFontNames.FirstOrDefault(font => string.Equals(font, name, StringComparison.OrdinalIgnoreCase))
        ?? SystemFontNames.FirstOrDefault(font => font == AppSettings.DefaultFontFamilyName)
        ?? SystemFontNames.FirstOrDefault(font => font == FallbackFontFamily)
        ?? SystemFonts.MessageFontFamily.Source;

    private static double LineHeight(double fontSize) => Math.Ceiling(fontSize * 1.2);

    internal void UpdateViewport(double width, double height)
    {
        _viewportWidth = width;
        _viewportHeight = height;
        RefreshLayoutScale();
    }

    private void RefreshLayoutScale()
    {
        // 对应 OverlayWindow 的外边距、头部、三行歌词和控制栏。固定预留两行，换句时上下行不跳动。
        const double horizontalPadding = 36;
        const double verticalPadding = 28;
        const double controlsAndGapsHeight = 72;
        var headerHeight = Math.Max(72, TitleLineHeight + Math.Max(ArtistLineHeight, 15) + 20);
        var contentHeight = headerHeight + 2 * SurroundingLyricLineHeight + CurrentLyricHeight + controlsAndGapsHeight;
        var widthScale = (_viewportWidth - horizontalPadding) / (DefaultWindowWidth - horizontalPadding);
        var heightScale = (_viewportHeight - verticalPadding) / Math.Max(DefaultWindowHeight - verticalPadding, contentHeight);
        LayoutScale = Math.Min(1.8, Math.Min(widthScale, heightScale));
    }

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

    partial void OnUseAlbumCoverBackgroundChanged(bool value)
    {
        RefreshBackground();
        _settings.Current.UseAlbumCoverBackground = value;
        _settings.SaveSoon();
    }

    partial void OnCoverChanged(ImageSource? value)
    {
        _blurredCover = null;
        if (UseAlbumCoverBackground && !IsTransparent)
        {
            RefreshBackground();
        }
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

    partial void OnIsPositionLockedChanged(bool value)
    {
        _settings.Current.PositionLocked = value;
        _settings.SaveSoon();
    }

    partial void OnAutoStartChanged(bool value)
    {
        if (StartupService.SetEnabled(value))
        {
            _settings.Current.AutoStart = value;
            _settings.SaveSoon();
        }
    }

    private void RefreshBackground()
    {
        if (!IsTransparent && UseAlbumCoverBackground && Cover is { } albumCover)
        {
            var bitmap = _blurredCover ??= BlurAlbumCover(albumCover);
            var bounds = new Rect(0, 0, bitmap.PixelWidth, bitmap.PixelHeight);
            var background = new DrawingGroup();
            background.Children.Add(new ImageDrawing(bitmap, bounds));
            background.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(140, 16, 16, 22)), null,
                new RectangleGeometry(bounds)));

            var albumBrush = new DrawingBrush(background)
            {
                Stretch = Stretch.UniformToFill,
                Opacity = Math.Clamp(BackgroundOpacity, 0, 1),
            };
            albumBrush.Freeze();
            BackgroundBrush = albumBrush;
            return;
        }

        // 透明模式下不能真的用 alpha=0：分层窗口的透明像素不参与命中测试，
        // 会导致整个面板拖不动。留 1/255 既看不出来，又能接住鼠标。
        var alpha = IsTransparent ? (byte)1 : (byte)Math.Clamp(BackgroundOpacity * 255, 0, 255);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, BackgroundColor.R, BackgroundColor.G, BackgroundColor.B));
        brush.Freeze();
        BackgroundBrush = brush;
    }

    private static BitmapSource BlurAlbumCover(ImageSource source)
    {
        const int size = 144;
        const int inset = 24;
        var image = new Image
        {
            Source = source,
            Stretch = Stretch.UniformToFill,
            Effect = new BlurEffect { Radius = 22, KernelType = KernelType.Gaussian },
        };
        var area = new Size(size, size);
        image.Measure(area);
        image.Arrange(new Rect(area));

        // 小图只渲染一次，并去掉模糊造成的半透明边缘。
        var rendered = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(image);
        var cropped = new CroppedBitmap(rendered, new Int32Rect(inset, inset, size - 2 * inset, size - 2 * inset));
        cropped.Freeze();
        return cropped;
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
        _temporaryHint = text;
        RefreshStatusText();
        _hintTimer.Stop();
        _hintTimer.Start();
    }

    private void RefreshStatusText() => StatusText = (_baseStatus, _temporaryHint) switch
    {
        (null, var hint) => hint,
        (var status, null) => status,
        (var status, var hint) => $"{status} · {hint}",
    };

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

        OnStatusChanged(_provider, _provider.Status);
        SongTitle = string.Empty;
        Artist = string.Empty;
        Cover = null;
        _lastCoverBytes = null;
        IsPlaying = false;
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
            PositionText = string.Empty;
            ApplyIndex(-1);
            return;
        }

        SongTitle = snapshot.Track.Title;
        Artist = snapshot.Track.Artist;
        IsPlaying = snapshot.IsPlaying;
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
            var lines = LyricTimeline.RemoveBlankLines(document.Lines).ToList();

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
        _baseStatus = IsDemoMode ? DemoStatus : string.IsNullOrWhiteSpace(status) ? null : status;
        RefreshStatusText();
    }

    private int IndexOf(TimeSpan position) => LyricTimeline.FindIndex(_lines, position);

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

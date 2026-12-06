using System.Diagnostics;
using System.Windows.Threading;
using NeteaseLyric.Models;
using NeteaseLyric.Services;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace NeteaseLyric.Providers;

/// <summary>
/// 用 Windows 系统媒体控件（SMTC）读取网易云音乐的播放状态。
/// 网易云 Win32 客户端自身不提供实时时间轴，需要 BetterNCM + InfLink-rs 补齐；
/// 时间轴缺失时退化为「内置计时器」，仍能按播放/暂停推进歌词位置。
/// </summary>
public sealed class SmtcPlaybackProvider : IPlaybackProvider
{
    /// <summary>网易云客户端 AUMID 关键字（cloudmusic.exe / CloudMusic.exe）。</summary>
    private static readonly string[] AppIdHints = ["cloudmusic", "netease"];

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan MaxExtrapolation = TimeSpan.FromSeconds(3);

    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _tickClock = Stopwatch.StartNew();

    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private string _sessionAppId = string.Empty;

    private string _title = string.Empty;
    private string _artist = string.Empty;
    private string? _songId;
    private byte[]? _cover;
    private TimeSpan _duration;
    private TimeSpan _virtualPosition;
    private TimeSpan _lastTickAt;
    private bool _propsDirty = true;
    private bool _hadSnapshot;
    private bool _polling;
    private bool _disposed;
    private bool _timelineUsable;
    private TimeSpan _lastDiagAt = TimeSpan.FromSeconds(-30);
    private TimeSpan _lastProgressAt = TimeSpan.FromSeconds(-30);
    private string? _status = "正在连接网易云…";

    public SmtcPlaybackProvider()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = PollInterval };
        _timer.Tick += async (_, _) => await PollAsync();
    }

    public string DisplayName => "SMTC · 网易云";

    public string? Status => _status;

    public event EventHandler<PlaybackSnapshot?>? SnapshotChanged;

    public event EventHandler<string?>? StatusChanged;

    public void Start()
    {
        if (_disposed)
        {
            return;
        }

        _timer.Start();
        CrashLog.Info("SMTC 轮询启动");
        _ = PollAsync();
    }

    private async Task PollAsync()
    {
        if (_polling || _disposed)
        {
            return;
        }

        _polling = true;
        try
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            var candidate = ResolveSession(_manager);
            if (candidate is null)
            {
                DetachSession();
                LogSessionDiagnostics(_manager);
                SetStatus("未找到网易云会话（需 BetterNCM + InfLink-rs）");
                PublishEmpty();
                return;
            }

            if (_session is null ||
                !string.Equals(_sessionAppId, candidate.SourceAppUserModelId ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                AttachSession(candidate);
            }

            if (_session is null)
            {
                return;
            }

            if (_propsDirty)
            {
                _propsDirty = false;
                await RefreshMediaPropertiesAsync(_session);
            }

            var info = TryCall(_session.GetPlaybackInfo);
            var timeline = TryCall(_session.GetTimelineProperties);
            if (info is null && timeline is null)
            {
                // 会话已失效（客户端重启等），下一轮重新解析
                DetachSession();
                SetStatus("网易云会话已断开，等待重连…");
                PublishEmpty();
                return;
            }

            var playing = info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            if (timeline is not null)
            {
                var total = timeline.EndTime - timeline.StartTime;
                if (total > TimeSpan.Zero)
                {
                    _duration = total;
                }
            }

            var position = EstimatePosition(info, timeline, playing);

            LogProgress(position, playing);

            SetStatus(_timelineUsable
                ? null
                : "SMTC · 网易云 · 无实时时间轴（进度为估算，建议装 InfLink-rs）");
            _hadSnapshot = true;
            SnapshotChanged?.Invoke(this, new PlaybackSnapshot(
                new TrackInfo(_title, _artist, null, _duration > TimeSpan.Zero ? _duration : null, _songId, _cover),
                position,
                playing));
        }
        catch (Exception ex)
        {
            CrashLog.Info($"SMTC 轮询异常: {ex.GetType().Name}: {ex.Message}");
            DetachSession();
            _manager = null;
            SetStatus("SMTC 读取失败：" + ex.Message);
            PublishEmpty();
        }
        finally
        {
            _polling = false;
        }
    }

    /// <summary>
    /// 计算当前播放位置：
    /// 有时间轴时用「时间轴 + 已过去的时间 × 速率」外推；
    /// 没有时间轴时用两次轮询之间的时间差累加（内置计时器兜底）。
    /// </summary>
    private TimeSpan EstimatePosition(
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? info,
        GlobalSystemMediaTransportControlsSessionTimelineProperties? timeline,
        bool playing)
    {
        var now = _tickClock.Elapsed;
        var delta = now - _lastTickAt;
        _lastTickAt = now;
        if (delta < TimeSpan.Zero || delta > TimeSpan.FromSeconds(2))
        {
            delta = TimeSpan.Zero;
        }

        var usable = timeline is not null && IsTimelineUsable(timeline);
        if (usable != _timelineUsable)
        {
            _timelineUsable = usable;
            CrashLog.Info(usable
                ? "SMTC 时间轴可用（InfLink-rs 已生效）"
                : "SMTC 时间轴缺失，改用内置计时器");
        }

        if (usable && timeline is not null)
        {
            var rate = info?.PlaybackRate is { } r && r > 0.1 && r < 8 ? r : 1.0;

            var since = DateTimeOffset.Now - timeline.LastUpdatedTime;
            if (since < TimeSpan.Zero)
            {
                since = TimeSpan.Zero;
            }
            else if (since > MaxExtrapolation)
            {
                since = MaxExtrapolation;
            }

            _virtualPosition = timeline.Position + TimeSpan.FromTicks((long)(since.Ticks * rate));
        }
        else if (playing)
        {
            _virtualPosition += delta;
        }

        return Clamp(_virtualPosition);
    }

    private static bool IsTimelineUsable(GlobalSystemMediaTransportControlsSessionTimelineProperties timeline)
    {
        // 未装 InfLink-rs 时：LastUpdatedTime 是 WinRT 的 1601 纪元，EndTime/Position 都是 0
        return timeline.LastUpdatedTime.Year > 2000 &&
               (timeline.EndTime > TimeSpan.Zero || timeline.Position > TimeSpan.Zero);
    }

    private TimeSpan Clamp(TimeSpan position)
    {
        if (position < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        if (_duration > TimeSpan.Zero && position > _duration)
        {
            return _duration;
        }

        return position;
    }

    private static GlobalSystemMediaTransportControlsSession? ResolveSession(
        GlobalSystemMediaTransportControlsSessionManager manager)
    {
        GlobalSystemMediaTransportControlsSession? fallback = null;

        foreach (var session in manager.GetSessions())
        {
            var appId = session.SourceAppUserModelId ?? string.Empty;
            if (!AppIdHints.Any(hint => appId.Contains(hint, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            fallback ??= session;

            // 网易云 3.1.41 上可能同时存在两条 cloudmusic.exe 会话：
            // 客户端自带的（无时间轴、小封面）与 InfLink-rs 的（有时间轴）。
            // 优先选带可用时间轴的那条，否则退化为第一条匹配的。
            if (HasUsableTimeline(session))
            {
                return session;
            }
        }

        return fallback;
    }

    private static bool HasUsableTimeline(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            return IsTimelineUsable(session.GetTimelineProperties());
        }
        catch
        {
            return false;
        }
    }

    /// <summary>每 5 秒记一次进度，用于验证位置是否真的在走。</summary>
    private void LogProgress(TimeSpan position, bool playing)
    {
        var now = _tickClock.Elapsed;
        if (now - _lastProgressAt < TimeSpan.FromSeconds(5))
        {
            return;
        }

        _lastProgressAt = now;

        var duration = _duration > TimeSpan.Zero ? $"{(int)_duration.TotalMinutes:00}:{_duration.Seconds:00}" : "--:--";
        CrashLog.Info(
            $"进度 {_title} - {_artist} | id={_songId ?? "-"} | {(int)position.TotalMinutes:00}:{position.Seconds:00}/{duration} | playing={playing} | 时间轴={(_timelineUsable ? "SMTC" : "内置计时器")}");
    }

    /// <summary>没匹配到网易云时，把当前所有 SMTC 会话的 AUMID 记下来，便于排查匹配规则。</summary>
    private void LogSessionDiagnostics(GlobalSystemMediaTransportControlsSessionManager manager)
    {
        var now = _tickClock.Elapsed;
        if (now - _lastDiagAt < TimeSpan.FromSeconds(20))
        {
            return;
        }

        _lastDiagAt = now;

        try
        {
            var ids = manager.GetSessions()
                .Select(s => s.SourceAppUserModelId)
                .Where(id => !string.IsNullOrWhiteSpace(id));

            CrashLog.Info($"未匹配到网易云会话；当前 SMTC 会话: [{string.Join(", ", ids)}]");
        }
        catch (Exception ex)
        {
            CrashLog.Info("读取 SMTC 会话列表失败: " + ex.Message);
        }
    }

    private void AttachSession(GlobalSystemMediaTransportControlsSession session)
    {
        DetachSession();

        _session = session;
        _sessionAppId = session.SourceAppUserModelId ?? string.Empty;
        _propsDirty = true;
        _virtualPosition = TimeSpan.Zero;
        _duration = TimeSpan.Zero;
        _cover = null;
        _lastTickAt = _tickClock.Elapsed;
        CrashLog.Info($"已连接 SMTC 会话: {_sessionAppId}");

        try
        {
            _session.MediaPropertiesChanged += OnMediaPropertiesChanged;
        }
        catch
        {
            // 会话可能已经关闭，下一轮会重新解析
        }
    }

    private void DetachSession()
    {
        if (_session is not null)
        {
            try
            {
                _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            }
            catch
            {
                // 忽略：会话已失效时退订会抛
            }
        }

        _session = null;
        _sessionAppId = string.Empty;
        _propsDirty = true;
    }

    private void OnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        MediaPropertiesChangedEventArgs args) => _propsDirty = true;

    private async Task RefreshMediaPropertiesAsync(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            var props = await session.TryGetMediaPropertiesAsync();
            if (props is null)
            {
                return;
            }

            var title = props.Title ?? string.Empty;
            var artist = props.Artist ?? string.Empty;
            if (string.IsNullOrWhiteSpace(artist))
            {
                artist = props.AlbumArtist ?? string.Empty;
            }

            // InfLink-rs 把歌曲 ID 放在「流派」里，格式 NCM-{id}
            var genre = props.Genres?.FirstOrDefault();
            var songId = genre is not null && genre.StartsWith("NCM-", StringComparison.Ordinal)
                ? genre[4..]
                : null;

            if (!string.Equals(title, _title, StringComparison.Ordinal) ||
                !string.Equals(artist, _artist, StringComparison.Ordinal) ||
                !string.Equals(songId, _songId, StringComparison.Ordinal))
            {
                _title = title;
                _artist = artist;
                _songId = songId;
                _virtualPosition = TimeSpan.Zero;
                _cover = await ReadThumbnailAsync(props);
            }
        }
        catch
        {
            // 读取失败不致命：下一轮再试
        }
    }

    /// <summary>读取 SMTC 的封面缩略图字节（InfLink-rs 会把它设成较高分辨率）。</summary>
    private static async Task<byte[]?> ReadThumbnailAsync(
        GlobalSystemMediaTransportControlsSessionMediaProperties props)
    {
        try
        {
            var reference = props.Thumbnail;
            if (reference is null)
            {
                return null;
            }

            using var stream = await reference.OpenReadAsync();
            var size = (uint)stream.Size;
            if (size == 0 || size > 8 * 1024 * 1024)
            {
                return null;
            }

            using var reader = new DataReader(stream);
            await reader.LoadAsync(size);

            var bytes = new byte[size];
            reader.ReadBytes(bytes);
            return bytes;
        }
        catch (Exception ex)
        {
            CrashLog.Info("读取封面失败: " + ex.Message);
            return null;
        }
    }

    private void PublishEmpty()
    {
        if (!_hadSnapshot)
        {
            return;
        }

        _hadSnapshot = false;
        SnapshotChanged?.Invoke(this, null);
    }

    private void SetStatus(string? status)
    {
        if (string.Equals(_status, status, StringComparison.Ordinal))
        {
            return;
        }

        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    private static T? TryCall<T>(Func<T> func)
        where T : class
    {
        try
        {
            return func();
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> TryTogglePlayPauseAsync()
    {
        var session = _session;
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TryTogglePlayPauseAsync();
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TrySkipNextAsync()
    {
        var session = _session;
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TrySkipNextAsync();
        }
        catch
        {
            return false;
        }
    }

    public async Task<bool> TrySkipPreviousAsync()
    {
        var session = _session;
        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TrySkipPreviousAsync();
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        DetachSession();
        _manager = null;
    }
}

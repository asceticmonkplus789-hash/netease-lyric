using System.Diagnostics;
using System.Windows.Threading;
using NeteaseLyric.Models;
using NeteaseLyric.Services;

namespace NeteaseLyric.Providers;

/// <summary>
/// 演示播放源：本地时钟推进，内容固定，用于没有真实 SMTC 会话时验证界面。
/// </summary>
public sealed class MockPlaybackProvider : IPlaybackProvider
{
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = new();

    private TimeSpan _basePosition = TimeSpan.Zero;
    private bool _isPlaying = true;
    private bool _disposed;

    public MockPlaybackProvider()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(120) };
        _timer.Tick += (_, _) => Tick();
    }

    public string DisplayName => "演示数据";

    public string? Status => "演示模式：本地示例歌词";

    public event EventHandler<PlaybackSnapshot?>? SnapshotChanged;

    public event EventHandler<string?>? StatusChanged;

    public void Start()
    {
        if (_disposed)
        {
            return;
        }

        _clock.Restart();
        _timer.Start();
        StatusChanged?.Invoke(this, Status);
        Tick();
    }

    private void Tick()
    {
        if (_disposed)
        {
            return;
        }

        var position = _basePosition + _clock.Elapsed;
        if (position >= DemoContent.Duration)
        {
            _basePosition = TimeSpan.Zero;
            _clock.Restart();
            position = TimeSpan.Zero;
        }

        Publish(position);
    }

    private void Publish(TimeSpan position)
    {
        var track = new TrackInfo(DemoContent.Title, DemoContent.Artist, null, DemoContent.Duration);
        SnapshotChanged?.Invoke(this, new PlaybackSnapshot(track, position, _isPlaying));
    }

    public Task<bool> TryTogglePlayPauseAsync()
    {
        _isPlaying = !_isPlaying;
        if (_isPlaying)
        {
            _clock.Start();
        }
        else
        {
            _clock.Stop();
        }

        Publish(_basePosition + _clock.Elapsed);
        return Task.FromResult(true);
    }

    public Task<bool> TrySkipNextAsync()
    {
        _basePosition = TimeSpan.Zero;
        _clock.Restart();
        Publish(_basePosition);
        return Task.FromResult(true);
    }

    public Task<bool> TrySkipPreviousAsync()
    {
        _basePosition = TimeSpan.Zero;
        _clock.Restart();
        Publish(_basePosition);
        return Task.FromResult(true);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _clock.Stop();
    }
}

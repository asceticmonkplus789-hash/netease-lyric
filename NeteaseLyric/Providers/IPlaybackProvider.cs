using NeteaseLyric.Models;

namespace NeteaseLyric.Providers;

/// <summary>
/// 播放状态来源抽象。当前实现：SMTC（主）与演示源（无真实播放时用）。
/// 后续若需要 CDP 兜底，再实现一个 CdpPlaybackProvider 即可，界面层不用改。
/// </summary>
public interface IPlaybackProvider : IDisposable
{
    /// <summary>来源名称，用于界面标注，如「SMTC · 网易云」。</summary>
    string DisplayName { get; }

    /// <summary>当前状态说明；正常时为 null。</summary>
    string? Status { get; }

    /// <summary>播放快照变化（位置、歌、播放状态）。快照为 null 表示当前没有可用会话。</summary>
    event EventHandler<PlaybackSnapshot?>? SnapshotChanged;

    /// <summary>状态说明变化。</summary>
    event EventHandler<string?>? StatusChanged;

    /// <summary>开始轮询。实现方保证在 UI 线程上触发事件。</summary>
    void Start();

    Task<bool> TryTogglePlayPauseAsync();

    Task<bool> TrySkipNextAsync();

    Task<bool> TrySkipPreviousAsync();
}

namespace NeteaseLyric.Services;

/// <summary>没有真实播放源时用于演示界面的固定内容。</summary>
internal static class DemoContent
{
    public const string Title = "M1 演示曲目";
    public const string Artist = "网易云桌面歌词插件 · 演示模式";

    /// <summary>演示用歌词总时长（最后一句 + 3 秒）。</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromSeconds(27);

    public const string Lrc =
        "[00:00.00]这是演示歌词，不是真实播放\n" +
        "[00:03.00]拖动窗口可移动，Esc 退出，右键有菜单\n" +
        "[00:06.00]真实播放位置来自系统媒体控件 SMTC\n" +
        "[00:09.00]网易云需要先装 BetterNCM + InfLink-rs\n" +
        "[00:12.00]歌词会随播放时间上滑并放大当前行\n" +
        "[00:15.00]没有真实会话时可右键进入演示模式\n" +
        "[00:18.00]下一步接入网易云歌词接口\n" +
        "[00:21.00]再做全局与单曲偏移校准\n" +
        "[00:24.00]（演示数据，请勿当真）";
}

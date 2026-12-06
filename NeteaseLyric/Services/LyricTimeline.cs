using NeteaseLyric.Models;

namespace NeteaseLyric.Services;

/// <summary>
/// 歌词时间轴查询：把「播放位置」映射到「第几句歌词」。
/// 抽成纯函数，方便单元测试与复用。
/// </summary>
public static class LyricTimeline
{
    /// <summary>
    /// 返回最后一个 <c>Time &lt;= position</c> 的下标；没有任何行满足时返回 -1（还没到第一句）。
    /// 要求 <paramref name="lines"/> 已按时间升序排列。
    /// </summary>
    public static int FindIndex(IReadOnlyList<LyricLine> lines, TimeSpan position)
    {
        var low = 0;
        var high = lines.Count - 1;
        var result = -1;

        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            if (lines[mid].Time <= position)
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

    /// <summary>把 LRC 解析结果里的空文本行去掉——间奏的纯时间戳行不该让当前句变空。</summary>
    public static IReadOnlyList<LyricLine> RemoveBlankLines(IEnumerable<LyricLine> lines)
    {
        return lines.Where(line => !string.IsNullOrWhiteSpace(line.Text)).ToList();
    }
}

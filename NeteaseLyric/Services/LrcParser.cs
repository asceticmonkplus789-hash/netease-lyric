using System.Text.RegularExpressions;
using NeteaseLyric.Models;

namespace NeteaseLyric.Services;

/// <summary>LRC 解析结果。</summary>
public sealed record LrcDocument(IReadOnlyList<LyricLine> Lines, int OffsetMs);

/// <summary>标准 LRC 歌词解析器（逐行，支持同一行多时间标签与 offset 标签）。</summary>
public static partial class LrcParser
{
    [GeneratedRegex(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled)]
    private static partial Regex TimeTagRegex();

    public static LrcDocument Parse(string lrc)
    {
        var lines = new List<LyricLine>();
        var offsetMs = 0;

        foreach (var raw in (lrc ?? string.Empty).Split('\n'))
        {
            var line = raw.TrimEnd('\r', '\n', ' ');
            if (line.Length == 0)
            {
                continue;
            }

            // [offset:+500] / [offset:-500]：整曲偏移
            var offsetMatch = Regex.Match(line, @"\[offset:([+-]?\d+)\]", RegexOptions.IgnoreCase);
            if (offsetMatch.Success)
            {
                offsetMs = int.Parse(offsetMatch.Groups[1].Value);
                continue;
            }

            var tags = TimeTagRegex().Matches(line);
            if (tags.Count == 0)
            {
                continue; // 元数据 [ar:]/[ti:] 或无效行
            }

            var text = TimeTagRegex().Replace(line, string.Empty).Trim();
            foreach (Match tag in tags)
            {
                lines.Add(new LyricLine(ToTimeSpan(tag), text));
            }
        }

        lines.Sort(static (a, b) => a.Time.CompareTo(b.Time));
        return new LrcDocument(lines, offsetMs);
    }

    private static TimeSpan ToTimeSpan(Match tag)
    {
        var minutes = int.Parse(tag.Groups[1].Value);
        var seconds = int.Parse(tag.Groups[2].Value);

        var fractionMs = 0;
        if (tag.Groups[3].Success)
        {
            var frac = tag.Groups[3].Value;
            fractionMs = (int)(int.Parse(frac) * Math.Pow(10, 3 - frac.Length));
        }

        return TimeSpan.FromMilliseconds((minutes * 60 + seconds) * 1000 + fractionMs);
    }
}

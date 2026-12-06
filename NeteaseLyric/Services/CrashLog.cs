using System.IO;

namespace NeteaseLyric.Services;

/// <summary>崩溃日志：写到 %LOCALAPPDATA%\NeteaseLyric\logs\crash.log，失败时静默忽略。</summary>
internal static class CrashLog
{
    private static readonly string LogFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NeteaseLyric",
        "logs");

    public static string LogFile => Path.Combine(LogFolder, "crash.log");

    /// <summary>运行诊断信息（SMTC 会话、时间轴可用性等），写到 app.log。</summary>
    public static void Info(string message)
    {
        try
        {
            Directory.CreateDirectory(LogFolder);
            File.AppendAllText(
                Path.Combine(LogFolder, "app.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch
        {
            // 诊断日志失败不影响主流程
        }
    }

    public static void Write(Exception exception, string context)
    {
        try
        {
            Directory.CreateDirectory(LogFolder);
            File.AppendAllText(
                LogFile,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // 日志本身失败不能再抛，否则会掩盖原始异常
        }
    }
}

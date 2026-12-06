using System.IO;
using Microsoft.Win32;

namespace NeteaseLyric.Services;

/// <summary>
/// 开机自启：写 <c>HKCU\...\CurrentVersion\Run</c>，并处理任务管理器的启用/禁用状态。
/// </summary>
public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKeyPath =
        @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "NeteaseLyric";

    /// <summary>当前是否真的会自启（Run 项存在且没有被任务管理器禁用）。</summary>
    public static bool IsEnabled()
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            if (runKey?.GetValue(ValueName) is not string command || command.Length == 0)
            {
                return false;
            }

            // StartupApproved 首个字节：0x02 启用、0x03 禁用
            using var approvedKey = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath);
            if (approvedKey?.GetValue(ValueName) is byte[] state && state.Length > 0 && state[0] == 0x03)
            {
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            CrashLog.Info("读取自启状态失败: " + ex.Message);
            return false;
        }
    }

    public static bool SetEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                var exePath = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exePath))
                {
                    exePath = Path.Combine(AppContext.BaseDirectory, "NeteaseLyric.exe");
                }

                using var runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
                runKey?.SetValue(ValueName, $"\"{exePath}\" --silent");

                // 清掉任务管理器留下的“禁用”标记，否则写了也不会启动
                using var approvedKey = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath, writable: true);
                approvedKey?.DeleteValue(ValueName, throwOnMissingValue: false);
            }
            else
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
                runKey?.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            CrashLog.Info($"开机自启已{(enabled ? "开启" : "关闭")}");
            return true;
        }
        catch (Exception ex)
        {
            CrashLog.Info($"设置开机自启失败({enabled}): {ex.Message}");
            return false;
        }
    }
}

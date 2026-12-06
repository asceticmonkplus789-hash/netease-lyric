using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Microsoft.Win32;

namespace NeteaseLyric.Services;

/// <summary>
/// 系统托盘图标：Shell_NotifyIcon 实现，消息窗口挂在 UI 线程上。
/// 左键切换歌词窗显示/隐藏，右键弹原生菜单。
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    public enum TrayCommand
    {
        None = 0,
        ToggleWindow = 1,
        Settings = 2,
        NudgeEarlier = 3,
        NudgeLater = 4,
        Exit = 5,
        TogglePositionLock = 6,
    }

    private const int WM_TRAYICON = 0x0400 + 2001; // WM_APP + 1
    private const int NIM_ADD = 0;
    private const int NIM_DELETE = 2;
    private const int NIF_MESSAGE = 0x1;
    private const int NIF_ICON = 0x2;
    private const int NIF_TIP = 0x4;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONUP = 0x0205;
    private const int IMAGE_ICON = 1;
    private const int LR_LOADFROMFILE = 0x10;
    private const int SM_CXSMICON = 49;
    private const uint MF_STRING = 0;
    private const uint MF_CHECKED = 0x8;
    private const uint MF_SEPARATOR = 0x800;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_NONOTIFY = 0x0080;
    private const int HWND_MESSAGE = -3;
    private const int IDI_APPLICATION = 32512;

    private readonly Action<TrayCommand> _onCommand;
    private readonly Func<bool> _isPositionLocked;
    private readonly HwndSource _source;
    private readonly IntPtr _windowHandle;
    private readonly IntPtr _iconHandle;
    private readonly bool _ownsIcon;

    /// <summary>Explorer 重启后会广播这个消息，需要在此时重新注册托盘图标。</summary>
    private static readonly int TaskbarCreatedMessage = (int)RegisterWindowMessage("TaskbarCreated");

    private NOTIFYICONDATA _data;
    private bool _disposed;

    public TrayIcon(Action<TrayCommand> onCommand, Func<bool> isPositionLocked)
    {
        _onCommand = onCommand;
        _isPositionLocked = isPositionLocked;

        var parameters = new HwndSourceParameters("NeteaseLyricTray")
        {
            WindowStyle = 0,
            ParentWindow = new IntPtr(HWND_MESSAGE),
        };

        _source = new HwndSource(parameters);
        _windowHandle = _source.Handle;
        _source.AddHook(WndProc);

        var lightTaskbar = UseLightTaskbar();
        ( _iconHandle, _ownsIcon ) = LoadIconHandle(lightTaskbar);

        _data = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _windowHandle,
            uID = 1,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = _iconHandle,
            szTip = "网易云桌面歌词（左键显示/隐藏，右键菜单）",
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
        };

        if (Shell_NotifyIcon(NIM_ADD, ref _data))
        {
            CrashLog.Info($"托盘图标已创建（{(lightTaskbar ? "浅色" : "深色")}任务栏）");
            LogIconPlacement();
        }
        else
        {
            CrashLog.Info("托盘图标创建失败（Shell_NotifyIcon 返回 false）");
        }
    }

    /// <summary>确认图标真的落在任务栏上；被折叠进「^」时也能看出来。</summary>
    private void LogIconPlacement()
    {
        var identifier = new NOTIFYICONIDENTIFIER
        {
            cbSize = Marshal.SizeOf<NOTIFYICONIDENTIFIER>(),
            hWnd = _windowHandle,
            uID = 1,
        };

        var result = Shell_NotifyIconGetRect(ref identifier, out var rect);
        if (result == 0)
        {
            CrashLog.Info(
                $"托盘图标位置: ({rect.Left},{rect.Top}) {rect.Right - rect.Left}x{rect.Bottom - rect.Top}");
        }
        else
        {
            CrashLog.Info($"托盘图标不在可见区域（hr=0x{result:X8}），可能被折叠进 ^ 里");
        }
    }

    /// <summary>浅色任务栏要用深色图标，反之用浅色图标。</summary>
    private static bool UseLightTaskbar()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value && value == 1;
        }
        catch
        {
            return false;
        }
    }

    private static (IntPtr Handle, bool Owns) LoadIconHandle(bool lightTaskbar)
    {
        var fileName = lightTaskbar ? "tray-dark.ico" : "tray-light.ico";
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
        var size = GetSystemMetrics(SM_CXSMICON);

        var handle = LoadImage(IntPtr.Zero, path, IMAGE_ICON, size, size, LR_LOADFROMFILE);
        if (handle != IntPtr.Zero)
        {
            return (handle, true);
        }

        CrashLog.Info($"托盘图标文件加载失败: {path}");
        return (LoadIcon(IntPtr.Zero, new IntPtr(IDI_APPLICATION)), false);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (TaskbarCreatedMessage != 0 && msg == TaskbarCreatedMessage)
        {
            // Explorer 重启（或开机时 shell 比我们晚就绪）：重新注册图标
            if (Shell_NotifyIcon(NIM_ADD, ref _data))
            {
                CrashLog.Info("Explorer 重启后已重新注册托盘图标");
            }
            else
            {
                CrashLog.Info("Explorer 重启后重新注册托盘图标失败");
            }

            handled = true;
            return IntPtr.Zero;
        }

        if (msg != WM_TRAYICON)
        {
            return IntPtr.Zero;
        }

        var mouseMessage = lParam.ToInt32() & 0xFFFF;
        CrashLog.Info($"托盘回调: 0x{mouseMessage:X4}");

        switch (mouseMessage)
        {
            case WM_LBUTTONUP:
                _onCommand(TrayCommand.ToggleWindow);
                handled = true;
                break;

            case WM_RBUTTONUP:
                ShowMenu();
                handled = true;
                break;
        }

        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            AppendMenu(menu, MF_STRING, (uint)TrayCommand.ToggleWindow, "显示 / 隐藏歌词窗");
            AppendMenu(menu, MF_STRING, (uint)TrayCommand.Settings, "设置…");
            AppendMenu(menu, _isPositionLocked() ? MF_CHECKED : MF_STRING, (uint)TrayCommand.TogglePositionLock, "锁定窗口位置和大小");
            AppendMenu(menu, MF_SEPARATOR, 0, string.Empty);
            AppendMenu(menu, MF_STRING, (uint)TrayCommand.NudgeEarlier, "歌词提前 0.5 秒");
            AppendMenu(menu, MF_STRING, (uint)TrayCommand.NudgeLater, "歌词延后 0.5 秒");
            AppendMenu(menu, MF_SEPARATOR, 0, string.Empty);
            AppendMenu(menu, MF_STRING, (uint)TrayCommand.Exit, "退出");

            GetCursorPos(out var point);

            // 不先抢前台，菜单点外面不会消失（Shell 通知图标的经典处理）
            SetForegroundWindow(_windowHandle);
            var command = TrackPopupMenuEx(
                menu,
                TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY,
                point.X,
                point.Y,
                _windowHandle,
                IntPtr.Zero);
            PostMessage(_windowHandle, 0, IntPtr.Zero, IntPtr.Zero);

            if (command > 0)
            {
                _onCommand((TrayCommand)command);
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            Shell_NotifyIcon(NIM_DELETE, ref _data);
        }
        catch
        {
            // 忽略：退出阶段资源可能已经释放
        }

        if (_ownsIcon && _iconHandle != IntPtr.Zero)
        {
            DestroyIcon(_iconHandle);
        }

        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;

        public uint dwState;
        public uint dwStateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;

        public uint uVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;

        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NOTIFYICONIDENTIFIER
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public Guid guidItem;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int message, ref NOTIFYICONDATA data);

    [DllImport("shell32.dll")]
    private static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER identifier, out RECT rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, int type, int cx, int cy, int load);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, uint id, string text);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(
        IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr parameters);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}

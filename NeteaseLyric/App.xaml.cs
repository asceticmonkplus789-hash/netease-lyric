using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using NeteaseLyric.Providers;
using NeteaseLyric.Services;
using NeteaseLyric.ViewModels;
using NeteaseLyric.Views;

namespace NeteaseLyric;

/// <summary>Interaction logic for App.xaml</summary>
public partial class App : Application
{
    private const int SW_SHOW = 5;

    private OverlayViewModel? _viewModel;
    private OverlayWindow? _window;
    private TrayIcon? _tray;
    private Mutex? _singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _singleInstance = new Mutex(true, @"Local\NeteaseLyric.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance)
        {
            CrashLog.Info("已有实例在运行，激活它并退出本次启动");
            ActivateExistingInstance();
            Shutdown();
            return;
        }

        try
        {
            CrashLog.Info($"应用启动 | 日志目录: {Path.GetDirectoryName(CrashLog.LogFile)}");

            var settings = new SettingsService();
            var calibration = new CalibrationService(settings);

            _viewModel = new OverlayViewModel(
                new SmtcPlaybackProvider(),
                new MockPlaybackProvider(),
                new LyricService(),
                settings,
                calibration);

            _window = new OverlayWindow(_viewModel);
            _window.Closed += (_, _) => _viewModel?.Dispose();

            // 开机自启带 --silent：只驻留托盘，不弹窗
            var silent = e.Args.Any(arg => string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase));
            if (silent)
            {
                CrashLog.Info("以 --silent 启动：仅驻留托盘");
            }
            else
            {
                _window.Show();
            }

            // --settings：启动后直接打开设置（托盘之外的备用入口，也方便做快捷方式）
            if (e.Args.Any(arg => string.Equals(arg, "--settings", StringComparison.OrdinalIgnoreCase)))
            {
                _window.OpenSettings();
            }

            _tray = new TrayIcon(OnTrayCommand, () => _viewModel?.IsPositionLocked == true);
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex, "startup");
            throw;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _viewModel?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnTrayCommand(TrayIcon.TrayCommand command)
    {
        switch (command)
        {
            case TrayIcon.TrayCommand.ToggleWindow:
                _window?.ToggleFromTray();
                break;

            case TrayIcon.TrayCommand.Settings:
                _window?.OpenSettings();
                break;

            case TrayIcon.TrayCommand.TogglePositionLock:
                if (_viewModel is { } viewModel)
                {
                    viewModel.IsPositionLocked = !viewModel.IsPositionLocked;
                }

                break;

            case TrayIcon.TrayCommand.NudgeEarlier:
                _viewModel?.NudgeEarlierCommand.Execute(null);
                break;

            case TrayIcon.TrayCommand.NudgeLater:
                _viewModel?.NudgeLaterCommand.Execute(null);
                break;

            case TrayIcon.TrayCommand.Exit:
                _window?.ExitApplication();
                break;
        }
    }

    /// <summary>第二次启动时，把已在运行的窗口叫到前台。</summary>
    private static void ActivateExistingInstance()
    {
        var handle = FindWindow(null, "网易云桌面歌词");
        if (handle == IntPtr.Zero)
        {
            return;
        }

        ShowWindow(handle, SW_SHOW);
        SetForegroundWindow(handle);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        CrashLog.Write(e.Exception, "dispatcher");
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? className, string windowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int command);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}

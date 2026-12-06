using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using NeteaseLyric.Services;
using NeteaseLyric.ViewModels;

namespace NeteaseLyric.Views;

public partial class OverlayWindow : Window
{
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_SYSCOMMAND = 0x0112;
    private const int WM_HOTKEY = 0x0312;
    private const int WM_SIZING = 0x0214;
    private const int WM_EXITSIZEMOVE = 0x0232;
    private const int SC_SIZE = 0xF000;
    private const int SC_MOVE = 0xF010;
    private const int HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13, HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

    private const int MOD_ALT = 0x0001;
    private const int MOD_CONTROL = 0x0002;
    private const int MOD_SHIFT = 0x0004;
    private const int MOD_NOREPEAT = 0x4000;
    private const int VK_LEFT = 0x25;
    private const int VK_RIGHT = 0x27;
    private const int VK_OEM_COMMA = 0xBC;
    private const int VK_OEM_PERIOD = 0xBE;
    private const int HotkeyEarlier = 0x1001;
    private const int HotkeyLater = 0x1002;

    private readonly DispatcherTimer _hideTimer;
    private readonly DispatcherTimer _sizeBadgeTimer;
    private readonly OverlayViewModel _viewModel;
    private IntPtr _handle;
    private bool _controlsVisible = true;
    private bool _resizing;
    private bool _exiting;
    private SettingsWindow? _settingsWindow;

    public OverlayWindow(OverlayViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        MinWidth = OverlayViewModel.MinimumWindowWidth;
        MinHeight = OverlayViewModel.MinimumWindowHeight;
        MaxWidth = OverlayViewModel.MaximumWindowWidth;
        MaxHeight = OverlayViewModel.MaximumWindowHeight;

        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3000) };
        _hideTimer.Tick += (_, _) => HideControls();
        _sizeBadgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _sizeBadgeTimer.Tick += (_, _) => HideSizeBadge();

        RestoreOrPositionWindow();
        ShowControls();
        SizeChanged += OnWindowSizeChanged;
        Closing += OnClosing;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_handle)?.AddHook(WndProc);
        RegisterHotKeys();
    }

    protected override void OnClosed(EventArgs e)
    {
        _hideTimer.Stop();
        _sizeBadgeTimer.Stop();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        UnregisterHotKeys();
        base.OnClosed(e);
    }

    /// <summary>
    /// 歌词微调热键。Ctrl+Alt+方向键常被显卡驱动占用，所以用 Ctrl+Alt+Shift+←/→，
    /// 失败时退回 Ctrl+Alt+, / Ctrl+Alt+.
    /// </summary>
    private void RegisterHotKeys()
    {
        var primary = MOD_CONTROL | MOD_ALT | MOD_SHIFT | MOD_NOREPEAT;

        if (!RegisterHotKey(_handle, HotkeyEarlier, (uint)primary, VK_LEFT) ||
            !RegisterHotKey(_handle, HotkeyLater, (uint)primary, VK_RIGHT))
        {
            UnregisterHotKey(_handle, HotkeyEarlier);
            UnregisterHotKey(_handle, HotkeyLater);

            var fallback = MOD_CONTROL | MOD_ALT | MOD_NOREPEAT;
            if (!RegisterHotKey(_handle, HotkeyEarlier, (uint)fallback, VK_OEM_COMMA) ||
                !RegisterHotKey(_handle, HotkeyLater, (uint)fallback, VK_OEM_PERIOD))
            {
                UnregisterHotKey(_handle, HotkeyEarlier);
                UnregisterHotKey(_handle, HotkeyLater);
                CrashLog.Info("歌词微调热键注册失败（Ctrl+Alt+Shift+←/→ 与 Ctrl+Alt+,/. 都被占用）");
                return;
            }

            CrashLog.Info("歌词微调热键: Ctrl+Alt+, / Ctrl+Alt+.");
            return;
        }

        CrashLog.Info("歌词微调热键: Ctrl+Alt+Shift+← / Ctrl+Alt+Shift+→");
    }

    private void UnregisterHotKeys()
    {
        if (_handle == IntPtr.Zero)
        {
            return;
        }

        UnregisterHotKey(_handle, HotkeyEarlier);
        UnregisterHotKey(_handle, HotkeyLater);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (ActualWidth >= MinWidth && ActualHeight >= MinHeight)
        {
            _viewModel.SaveWindowPlacement(Left, Top, ActualWidth, ActualHeight);
        }

        if (_exiting)
        {
            return;
        }

        // 有托盘时，关闭 = 隐藏；真正退出走托盘菜单
        e.Cancel = true;
        Hide();
        CrashLog.Info("歌词窗已隐藏到托盘（退出请用托盘菜单）");
    }

    /// <summary>托盘左键：在显示 / 隐藏之间切换。</summary>
    public void ToggleFromTray()
    {
        if (IsVisible)
        {
            Hide();
            CrashLog.Info("歌词窗已隐藏到托盘");
            return;
        }

        RestoreFromTray();
    }

    public void RestoreFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();

        if (_handle != IntPtr.Zero)
        {
            SetForegroundWindow(_handle);
        }

        CrashLog.Info("歌词窗已从托盘恢复");
    }

    /// <summary>托盘「退出」：真正关闭应用。</summary>
    public void ExitApplication()
    {
        _exiting = true;
        Close();
    }

    private void RestoreOrPositionWindow()
    {
        if (_viewModel.WindowLeft is { } left && _viewModel.WindowTop is { } top &&
            IsOnScreen(left, top, Width, Height))
        {
            Left = left;
            Top = top;
            return;
        }

        PositionAtBottomCenter();
    }

    private static bool IsOnScreen(double left, double top, double width, double height)
    {
        const double tolerance = 80;
        var minX = SystemParameters.VirtualScreenLeft - tolerance;
        var minY = SystemParameters.VirtualScreenTop - tolerance;
        var maxX = minX + SystemParameters.VirtualScreenWidth + tolerance * 2;
        var maxY = minY + SystemParameters.VirtualScreenHeight + tolerance * 2;

        return left >= minX && top >= minY && left + width <= maxX && top + height <= maxY;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_SYSCOMMAND && _viewModel.IsPositionLocked &&
            (wParam.ToInt64() & 0xFFF0) is SC_SIZE or SC_MOVE)
        {
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_SIZING && !_resizing && !_viewModel.IsPositionLocked)
        {
            _sizeBadgeTimer.Stop();
            _resizing = true;
            UpdateSizeBadge(ActualWidth, ActualHeight);
            SizeBadge.Visibility = Visibility.Visible;
        }

        if (msg == WM_EXITSIZEMOVE && _resizing)
        {
            _resizing = false;
            _sizeBadgeTimer.Start();
        }

        if (msg == WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case HotkeyEarlier:
                    _viewModel.NudgeEarlierCommand.Execute(null);
                    handled = true;
                    return IntPtr.Zero;
                case HotkeyLater:
                    _viewModel.NudgeLaterCommand.Execute(null);
                    handled = true;
                    return IntPtr.Zero;
            }
        }

        if (msg == WM_NCHITTEST && !_viewModel.IsPositionLocked)
        {
            var x = unchecked((short)(long)lParam);
            var y = unchecked((short)((long)lParam >> 16));
            var point = PointFromScreen(new Point(x, y));

            const double border = 8;
            var left = point.X <= border;
            var right = point.X >= ActualWidth - border;
            var top = point.Y <= border;
            var bottom = point.Y >= ActualHeight - border;

            if (top && left) { handled = true; return new IntPtr(HTTOPLEFT); }
            if (top && right) { handled = true; return new IntPtr(HTTOPRIGHT); }
            if (bottom && left) { handled = true; return new IntPtr(HTBOTTOMLEFT); }
            if (bottom && right) { handled = true; return new IntPtr(HTBOTTOMRIGHT); }
            if (top) { handled = true; return new IntPtr(HTTOP); }
            if (bottom) { handled = true; return new IntPtr(HTBOTTOM); }
            if (left) { handled = true; return new IntPtr(HTLEFT); }
            if (right) { handled = true; return new IntPtr(HTRIGHT); }
        }

        return IntPtr.Zero;
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var size = e.NewSize;
        _viewModel.UpdateViewport(size.Width, size.Height);
        if (_resizing)
        {
            UpdateSizeBadge(size.Width, size.Height);
        }
    }

    private void UpdateSizeBadge(double width, double height) => SizeBadgeText.Text = $"{width:F0} × {height:F0}";

    private void HideSizeBadge()
    {
        _sizeBadgeTimer.Stop();
        SizeBadge.Visibility = Visibility.Collapsed;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlayViewModel.CurrentLine))
        {
            AnimateCurrentLine();
        }
    }

    /// <summary>换句时让当前行轻微上滑 + 淡入。</summary>
    private void AnimateCurrentLine()
    {
        var duration = TimeSpan.FromMilliseconds(260);

        CurrentLineText.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(0.2, 1.0, duration));

        CurrentLineShift.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, duration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            });
    }

    private void PositionAtBottomCenter()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Bottom - Height - 60;
    }

    private void RootPanel_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && !_viewModel.IsPositionLocked)
        {
            DragMove();
        }
    }

    private void RootPanel_MouseEnter(object sender, MouseEventArgs e) => ShowControls();

    private void RootPanel_MouseMove(object sender, MouseEventArgs e) => ShowControls();

    private void ShowControls()
    {
        _hideTimer.Stop();
        _hideTimer.Start();

        if (_controlsVisible)
        {
            return;
        }

        _controlsVisible = true;
        ControlBar.IsHitTestVisible = true;
        ControlBar.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200)));
    }

    private void HideControls()
    {
        _hideTimer.Stop();

        if (!_controlsVisible)
        {
            return;
        }

        _controlsVisible = false;
        ControlBar.IsHitTestVisible = false;
        ControlBar.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(250)));
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }

    public void OpenSettings()
    {
        if (!IsVisible)
        {
            RestoreFromTray();
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_viewModel) { Owner = this };
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }

    private void ExitMenuItem_Click(object sender, RoutedEventArgs e)
    {
        // 有托盘时 Close() 只会隐藏，退出必须走这条
        ExitApplication();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}

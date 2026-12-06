using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NeteaseLyric.ViewModels;

namespace NeteaseLyric.Views;

public partial class SettingsWindow : Window
{
    private readonly OverlayViewModel _viewModel;

    public SettingsWindow(OverlayViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        // 初始状态按当前设置回填（避免 Checked 事件在构造期误触发）
        if (_viewModel.IsTopmost)
        {
            TopmostRadio.IsChecked = true;
        }
        else
        {
            DesktopRadio.IsChecked = true;
        }
    }

    private void ColorSwatch_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Background is SolidColorBrush brush)
        {
            _viewModel.BackgroundColor = brush.Color;
        }
    }

    private void TopmostRadio_Checked(object sender, RoutedEventArgs e) => _viewModel.IsTopmost = true;

    private void DesktopRadio_Checked(object sender, RoutedEventArgs e) => _viewModel.IsTopmost = false;
}

using System.Windows;
using System.Windows.Controls;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(
        MainViewModel mainViewModel, ChartViewModel chartViewModel, SettingsViewModel settingsViewModel,
        TradeControlViewModel tradeControlViewModel, AlertsViewModel alertsViewModel, LiveGatingViewModel liveGatingViewModel)
    {
        InitializeComponent();
        DataContext = mainViewModel;
        ChartTabRoot.DataContext = chartViewModel;
        SettingsTabRoot.DataContext = settingsViewModel;
        TradeControlTabRoot.DataContext = tradeControlViewModel;
        AlertsTabRoot.DataContext = alertsViewModel;
        LiveGatingTabRoot.DataContext = liveGatingViewModel;

        Loaded += async (_, _) => await mainViewModel.RefreshAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// <see cref="PasswordBox.Password"/> cannot be data-bound (WPF deliberately keeps a
    /// password out of the binding/undo infrastructure) — this is the standard, accepted way to
    /// bridge it into the view model, not business logic living in code-behind: it does nothing
    /// but copy the current value across.
    /// </summary>
    private void ReauthSecretBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        if (TradeControlTabRoot.DataContext is TradeControlViewModel viewModel && sender is PasswordBox passwordBox)
        {
            viewModel.ReauthSecretInput = passwordBox.Password;
        }
    }
}

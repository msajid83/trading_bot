using System.Windows;
using TradingBot.Contracts.Ipc;
using TradingBot.Contracts.Process;
using TradingBot.Desktop.Notifications;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application, IDisposable
{
    private SingleInstanceGuard? _singleInstanceGuard;
    private WindowsToastNotifier? _toastNotifier;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceGuard = new SingleInstanceGuard("TradingBot.Desktop");

        if (!_singleInstanceGuard.IsPrimaryInstance)
        {
            MessageBox.Show(
                "TradingBot Desktop is already running.",
                "TradingBot",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            _singleInstanceGuard.Dispose();
            Shutdown();
            return;
        }

        _toastNotifier = new WindowsToastNotifier();

        var viewModel = new MainViewModel(new HealthIpcClient(), new DashboardIpcClient(), TimeProvider.System);
        var chartViewModel = new ChartViewModel(new ChartIpcClient());
        var settingsViewModel = new SettingsViewModel(new PolicyIpcClient());
        var tradeControlViewModel = new TradeControlViewModel(new TradeControlIpcClient());
        var alertsViewModel = new AlertsViewModel(new AlertsIpcClient(), _toastNotifier.Show);
        var liveGatingViewModel = new LiveGatingViewModel(new LiveGatingIpcClient());
        var window = new MainWindow(viewModel, chartViewModel, settingsViewModel, tradeControlViewModel, alertsViewModel, liveGatingViewModel);
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        _singleInstanceGuard?.Dispose();
        _toastNotifier?.Dispose();
        GC.SuppressFinalize(this);
    }
}

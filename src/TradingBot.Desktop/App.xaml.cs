using System.Windows;
using TradingBot.Contracts.Ipc;
using TradingBot.Contracts.Process;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application, IDisposable
{
    private SingleInstanceGuard? _singleInstanceGuard;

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

        var viewModel = new MainViewModel(new HealthIpcClient(), new DashboardIpcClient(), TimeProvider.System);
        var chartViewModel = new ChartViewModel(new ChartIpcClient());
        var settingsViewModel = new SettingsViewModel(new PolicyIpcClient());
        var tradeControlViewModel = new TradeControlViewModel(new TradeControlIpcClient());
        var window = new MainWindow(viewModel, chartViewModel, settingsViewModel, tradeControlViewModel);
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
        GC.SuppressFinalize(this);
    }
}

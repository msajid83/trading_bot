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
        var window = new MainWindow { DataContext = viewModel };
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

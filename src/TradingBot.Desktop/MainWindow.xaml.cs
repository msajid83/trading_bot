using System.Windows;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel mainViewModel, ChartViewModel chartViewModel, SettingsViewModel settingsViewModel)
    {
        InitializeComponent();
        DataContext = mainViewModel;
        ChartTabRoot.DataContext = chartViewModel;
        SettingsTabRoot.DataContext = settingsViewModel;

        Loaded += async (_, _) => await mainViewModel.RefreshAsync().ConfigureAwait(true);
    }
}

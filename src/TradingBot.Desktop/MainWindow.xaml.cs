using System.Windows;
using TradingBot.Desktop.ViewModels;

namespace TradingBot.Desktop;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            if (DataContext is MainViewModel viewModel)
            {
                await viewModel.RefreshAsync().ConfigureAwait(true);
            }
        };
    }
}

using System.IO;
using System.Windows.Input;
using TradingBot.Contracts.Ipc;
using TradingBot.Desktop.Charting;
using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.ViewModels;

/// <summary>
/// Backs the chart panel: query the Service for one symbol's recent OHLCV candles over the chart
/// IPC channel and turn them into pixel-space <see cref="CandleShape"/>s via
/// <see cref="ChartRenderer"/> for direct XAML binding. Trade markers are always reported
/// unavailable by the Service (no persisted trade history exists yet — see
/// <c>Contracts.Ipc.ChartResponse</c>'s own doc comment) and surfaced here the same honest way
/// every other not-yet-available dashboard panel already is.
/// </summary>
public sealed class ChartViewModel : ObservableObject
{
    /// <summary>Fixed drawing surface size the chart canvas in XAML is set to match.</summary>
    public const double ChartWidth = 760;

    public const double ChartHeight = 300;

    private readonly IChartIpcClient _chartIpcClient;

    private string _symbolInput = "BTCUSDT";
    private string _candlesStatus = "Not fetched yet";
    private IReadOnlyList<CandleShape> _candleShapes = [];
    private string _tradeMarkersStatus = "Not fetched yet";

    public ChartViewModel(IChartIpcClient chartIpcClient)
    {
        _chartIpcClient = chartIpcClient;
        RefreshCommand = new RelayCommand(RefreshAsync);
    }

    public string SymbolInput
    {
        get => _symbolInput;
        set => SetProperty(ref _symbolInput, value);
    }

    public string CandlesStatus
    {
        get => _candlesStatus;
        private set => SetProperty(ref _candlesStatus, value);
    }

    public IReadOnlyList<CandleShape> CandleShapes
    {
        get => _candleShapes;
        private set => SetProperty(ref _candleShapes, value);
    }

    public string TradeMarkersStatus
    {
        get => _tradeMarkersStatus;
        private set => SetProperty(ref _tradeMarkersStatus, value);
    }

    public ICommand RefreshCommand { get; }

    public async Task RefreshAsync()
    {
        try
        {
            ChartResponse response = await _chartIpcClient
                .GetChartAsync(new ChartRequest { Symbol = SymbolInput }, TimeSpan.FromSeconds(5), CancellationToken.None)
                .ConfigureAwait(true);

            CandlesStatus = response.CandlesAvailable ? "Available" : $"Unavailable: {response.CandlesUnavailableReason}";
            CandleShapes = ChartRenderer.BuildCandleShapes(response.Candles, ChartWidth, ChartHeight);
            TradeMarkersStatus = response.TradeMarkersAvailable ? "Available" : $"Unavailable: {response.TradeMarkersUnavailableReason}";
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException)
        {
            CandlesStatus = "Disconnected from Service";
            CandleShapes = [];
            TradeMarkersStatus = "Disconnected from Service";
        }
    }
}

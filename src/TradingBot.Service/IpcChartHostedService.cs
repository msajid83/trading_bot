using TradingBot.Application.Charting;
using TradingBot.Application.Diagnostics;
using TradingBot.Contracts.Ipc;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Service;

/// <summary>
/// Hosts the chart named-pipe server for the lifetime of the Service, mapping
/// <see cref="ChartDataService"/>'s Application-level result onto the wire DTO. Trade markers are
/// always reported unavailable — see <see cref="ChartResponse"/>'s own doc comment — composed
/// directly here rather than threaded through an Application-level type that would only ever
/// hold one value.
/// </summary>
public sealed partial class IpcChartHostedService(
    ChartDataService chartDataService,
    ILogger<IpcChartHostedService> logger,
    ICorrelationIdAccessor correlationIdAccessor)
    : BackgroundService
{
    private const string TradeMarkersUnavailableReason =
        "No persisted trade history exists in this build, so there is nothing to mark on the chart yet.";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new ChartIpcServer(HandleRequestAsync, ex => LogConnectionError(logger, ex));
        return server.RunAsync(stoppingToken);
    }

    private async Task<ChartResponse> HandleRequestAsync(ChartRequest request, CancellationToken cancellationToken)
    {
        using IDisposable scope = correlationIdAccessor.Push(CorrelationId.From(request.CorrelationId));
        LogHandlingRequest(logger, request.Symbol);

        Symbol symbol;

        try
        {
            symbol = Symbol.Create(request.Symbol);
        }
        catch (ArgumentException ex)
        {
            return new ChartResponse
            {
                CandlesAvailable = false,
                CandlesUnavailableReason = ex.Message,
                Candles = [],
                TradeMarkersAvailable = false,
                TradeMarkersUnavailableReason = TradeMarkersUnavailableReason,
                TradeMarkers = [],
            };
        }

        ChartSnapshot snapshot = await chartDataService.GetChartAsync(symbol, request.CandleCount, cancellationToken).ConfigureAwait(false);

        return new ChartResponse
        {
            CandlesAvailable = snapshot.CandlesAvailable,
            CandlesUnavailableReason = snapshot.CandlesUnavailableReason,
            Candles = [.. snapshot.Candles.Select(c => new ChartCandleDto
            {
                OpenTimeUtc = c.OpenTimeUtc.Value, Open = c.Open, High = c.High, Low = c.Low, Close = c.Close, Volume = c.Volume,
            })],
            TradeMarkersAvailable = false,
            TradeMarkersUnavailableReason = TradeMarkersUnavailableReason,
            TradeMarkers = [],
        };
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "Handling a chart IPC request for {Symbol}.")]
    private static partial void LogHandlingRequest(ILogger logger, string symbol);

    [LoggerMessage(Level = LogLevel.Warning, Message = "IPC connection error while serving a chart request.")]
    private static partial void LogConnectionError(ILogger logger, Exception exception);
}

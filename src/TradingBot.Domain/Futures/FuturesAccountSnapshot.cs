using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Futures;

/// <summary>The full response of Binance's signed <c>GET /fapi/v2/account</c> endpoint: wallet/
/// margin balances, unrealized P&amp;L, and every position entry — the futures analog of
/// <c>Domain.Account.AccountSnapshot</c>. Deliberately its own record rather than an extension of
/// that type: futures balances have no "free"/"locked" split, and carry margin-ratio/unrealized-PnL
/// concepts spot balances don't have at all.</summary>
public sealed record FuturesAccountSnapshot
{
    private FuturesAccountSnapshot(
        bool canTrade, decimal totalWalletBalance, decimal totalMarginBalance, decimal totalUnrealizedProfit,
        decimal totalMaintMargin, decimal availableBalance, IReadOnlyList<FuturesPosition> positions, Instant updateTimeUtc)
    {
        CanTrade = canTrade;
        TotalWalletBalance = totalWalletBalance;
        TotalMarginBalance = totalMarginBalance;
        TotalUnrealizedProfit = totalUnrealizedProfit;
        TotalMaintMargin = totalMaintMargin;
        AvailableBalance = availableBalance;
        Positions = positions;
        UpdateTimeUtc = updateTimeUtc;
    }

    public bool CanTrade { get; }

    public decimal TotalWalletBalance { get; }

    public decimal TotalMarginBalance { get; }

    /// <summary>Can be negative — an open position currently underwater.</summary>
    public decimal TotalUnrealizedProfit { get; }

    public decimal TotalMaintMargin { get; }

    public decimal AvailableBalance { get; }

    public IReadOnlyList<FuturesPosition> Positions { get; }

    public Instant UpdateTimeUtc { get; }

    public static FuturesAccountSnapshot Create(
        bool canTrade, decimal totalWalletBalance, decimal totalMarginBalance, decimal totalUnrealizedProfit,
        decimal totalMaintMargin, decimal availableBalance, IReadOnlyList<FuturesPosition> positions, Instant updateTimeUtc)
    {
        Guard.AgainstNegative(totalWalletBalance, nameof(totalWalletBalance));
        Guard.AgainstNegative(totalMaintMargin, nameof(totalMaintMargin));
        Guard.AgainstNull(positions, nameof(positions));

        return new FuturesAccountSnapshot(
            canTrade, totalWalletBalance, totalMarginBalance, totalUnrealizedProfit, totalMaintMargin, availableBalance, positions, updateTimeUtc);
    }
}

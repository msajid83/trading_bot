using TradingBot.Domain.Positions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>One open (or flat) position entry from Binance's <c>/fapi/v2/account</c> response.
/// <see cref="PositionAmt"/> is signed — positive is long, negative is short, zero is flat (no
/// position currently open on this symbol) — matching Binance's own <c>positionAmt</c> field
/// exactly rather than splitting it into a separate side/magnitude pair. <see cref="PositionSide"/>
/// reuses <c>Domain.Positions.PositionSide</c> (already established by stage 26) and is
/// <see langword="null"/> under <see cref="Futures.PositionMode.OneWay"/> mode — the platform's
/// only permitted mode — since Binance reports a fixed <c>"BOTH"</c> sentinel there rather than a
/// real side; <see cref="PositionAmt"/>'s sign is the actual direction in that mode.</summary>
public sealed record FuturesPosition
{
    private FuturesPosition(
        Symbol symbol, PositionSide? positionSide, MarginType marginType, int leverage,
        decimal entryPrice, decimal positionAmt, decimal unrealizedProfit, decimal isolatedMargin, Instant updateTimeUtc)
    {
        Symbol = symbol;
        PositionSide = positionSide;
        MarginType = marginType;
        Leverage = leverage;
        EntryPrice = entryPrice;
        PositionAmt = positionAmt;
        UnrealizedProfit = unrealizedProfit;
        IsolatedMargin = isolatedMargin;
        UpdateTimeUtc = updateTimeUtc;
    }

    public Symbol Symbol { get; }

    public PositionSide? PositionSide { get; }

    public MarginType MarginType { get; }

    public int Leverage { get; }

    public decimal EntryPrice { get; }

    /// <summary>Signed contract quantity: positive is long, negative is short, zero is flat.</summary>
    public decimal PositionAmt { get; }

    public decimal UnrealizedProfit { get; }

    /// <summary>Zero when <see cref="MarginType"/> is <see cref="Futures.MarginType.Cross"/> —
    /// isolated margin is only allocated per-position under <see cref="Futures.MarginType.Isolated"/>.</summary>
    public decimal IsolatedMargin { get; }

    public Instant UpdateTimeUtc { get; }

    public bool IsFlat => PositionAmt == 0m;

    public static FuturesPosition Create(
        Symbol symbol, PositionSide? positionSide, MarginType marginType, int leverage,
        decimal entryPrice, decimal positionAmt, decimal unrealizedProfit, decimal isolatedMargin, Instant updateTimeUtc)
    {
        Guard.AgainstNegativeOrZero(leverage, nameof(leverage));
        Guard.AgainstNegative(entryPrice, nameof(entryPrice));
        Guard.AgainstNegative(isolatedMargin, nameof(isolatedMargin));

        return new FuturesPosition(symbol, positionSide, marginType, leverage, entryPrice, positionAmt, unrealizedProfit, isolatedMargin, updateTimeUtc);
    }
}

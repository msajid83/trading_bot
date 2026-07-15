using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Futures;

/// <summary>
/// Everything about one tradable USDS-M futures contract that the platform needs from Binance's
/// <c>/fapi/v1/exchangeInfo</c> endpoint. Deliberately its own record rather than an extension of
/// <see cref="ExchangeSymbolInfo"/> — that type's <c>IsSpotTradingAllowed</c> field and the spot
/// <c>exchangeInfo</c> contract it mirrors have no futures-only concept of a settlement/margin
/// asset, price/quantity precision reported directly (not solely derived from filters), or a
/// contract type ("PERPETUAL" vs. a dated future). <see cref="PriceFilter"/>/
/// <see cref="LotSizeFilter"/>/<see cref="RateLimitRule"/>/<see cref="SymbolTradingStatus"/> are
/// reused as-is from <c>Domain.Exchange</c> since Binance's futures API reports the identical
/// filter/status shapes for those. <see cref="MarketLotSizeFilter"/> is futures' separate
/// <c>MARKET_LOT_SIZE</c> filter (spot has no equivalent), reusing <see cref="LotSizeFilter"/>'s
/// shape since the two filters carry the same three fields.
/// </summary>
public sealed record FuturesSymbolInfo
{
    private FuturesSymbolInfo(
        Symbol symbol,
        SymbolTradingStatus status,
        Asset baseAsset,
        Asset quoteAsset,
        Asset marginAsset,
        int pricePrecision,
        int quantityPrecision,
        PriceFilter? priceFilter,
        LotSizeFilter? lotSizeFilter,
        LotSizeFilter? marketLotSizeFilter,
        NotionalFilter? minNotionalFilter)
    {
        Symbol = symbol;
        Status = status;
        BaseAsset = baseAsset;
        QuoteAsset = quoteAsset;
        MarginAsset = marginAsset;
        PricePrecision = pricePrecision;
        QuantityPrecision = quantityPrecision;
        PriceFilter = priceFilter;
        LotSizeFilter = lotSizeFilter;
        MarketLotSizeFilter = marketLotSizeFilter;
        MinNotionalFilter = minNotionalFilter;
    }

    public Symbol Symbol { get; }

    public SymbolTradingStatus Status { get; }

    public Asset BaseAsset { get; }

    public Asset QuoteAsset { get; }

    /// <summary>The asset a position's margin is denominated in — always <c>USDT</c> or
    /// <c>USDC</c> for USDS-M futures (as opposed to COIN-M futures, which this codebase does not
    /// support).</summary>
    public Asset MarginAsset { get; }

    public int PricePrecision { get; }

    public int QuantityPrecision { get; }

    public PriceFilter? PriceFilter { get; }

    public LotSizeFilter? LotSizeFilter { get; }

    public LotSizeFilter? MarketLotSizeFilter { get; }

    public NotionalFilter? MinNotionalFilter { get; }

    public static FuturesSymbolInfo Create(
        Symbol symbol,
        SymbolTradingStatus status,
        Asset baseAsset,
        Asset quoteAsset,
        Asset marginAsset,
        int pricePrecision,
        int quantityPrecision,
        PriceFilter? priceFilter,
        LotSizeFilter? lotSizeFilter,
        LotSizeFilter? marketLotSizeFilter,
        NotionalFilter? minNotionalFilter)
    {
        if (pricePrecision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pricePrecision), pricePrecision, "Value must not be negative.");
        }

        if (quantityPrecision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantityPrecision), quantityPrecision, "Value must not be negative.");
        }

        return new FuturesSymbolInfo(
            symbol, status, baseAsset, quoteAsset, marginAsset, pricePrecision, quantityPrecision,
            priceFilter, lotSizeFilter, marketLotSizeFilter, minNotionalFilter);
    }
}

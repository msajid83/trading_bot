using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Exchange;

/// <summary>
/// Everything about one tradable symbol that the platform needs from Binance's
/// <c>exchangeInfo</c> endpoint: identity, status, precision, and the filters that constrain a
/// valid order. Filters are nullable because the exchange's filter set for a symbol is not
/// contractually fixed — a filter type this codebase doesn't parse (or a symbol that genuinely
/// lacks one) must not prevent the rest of the symbol's data from being usable.
/// </summary>
public sealed record ExchangeSymbolInfo
{
    private ExchangeSymbolInfo(
        Symbol symbol,
        SymbolTradingStatus status,
        Asset baseAsset,
        int baseAssetPrecision,
        Asset quoteAsset,
        int quoteAssetPrecision,
        bool isSpotTradingAllowed,
        PriceFilter? priceFilter,
        LotSizeFilter? lotSizeFilter,
        NotionalFilter? notionalFilter)
    {
        Symbol = symbol;
        Status = status;
        BaseAsset = baseAsset;
        BaseAssetPrecision = baseAssetPrecision;
        QuoteAsset = quoteAsset;
        QuoteAssetPrecision = quoteAssetPrecision;
        IsSpotTradingAllowed = isSpotTradingAllowed;
        PriceFilter = priceFilter;
        LotSizeFilter = lotSizeFilter;
        NotionalFilter = notionalFilter;
    }

    public Symbol Symbol { get; }

    public SymbolTradingStatus Status { get; }

    public Asset BaseAsset { get; }

    public int BaseAssetPrecision { get; }

    public Asset QuoteAsset { get; }

    public int QuoteAssetPrecision { get; }

    public bool IsSpotTradingAllowed { get; }

    public PriceFilter? PriceFilter { get; }

    public LotSizeFilter? LotSizeFilter { get; }

    public NotionalFilter? NotionalFilter { get; }

    public static ExchangeSymbolInfo Create(
        Symbol symbol,
        SymbolTradingStatus status,
        Asset baseAsset,
        int baseAssetPrecision,
        Asset quoteAsset,
        int quoteAssetPrecision,
        bool isSpotTradingAllowed,
        PriceFilter? priceFilter,
        LotSizeFilter? lotSizeFilter,
        NotionalFilter? notionalFilter)
    {
        if (baseAssetPrecision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseAssetPrecision), baseAssetPrecision, "Value must not be negative.");
        }

        if (quoteAssetPrecision < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quoteAssetPrecision), quoteAssetPrecision, "Value must not be negative.");
        }

        return new ExchangeSymbolInfo(
            symbol, status, baseAsset, baseAssetPrecision, quoteAsset, quoteAssetPrecision,
            isSpotTradingAllowed, priceFilter, lotSizeFilter, notionalFilter);
    }
}

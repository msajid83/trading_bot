using TradingBot.Domain.Exchange;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class ExchangeSymbolInfoTests
{
    private static ExchangeSymbolInfo CreateSut(PriceFilter? priceFilter = null, LotSizeFilter? lotSizeFilter = null, NotionalFilter? notionalFilter = null) =>
        ExchangeSymbolInfo.Create(
            Symbol.Create("BTCUSDT"),
            SymbolTradingStatus.Trading,
            Asset.Create("BTC"),
            8,
            Asset.Create("USDT"),
            2,
            isSpotTradingAllowed: true,
            priceFilter,
            lotSizeFilter,
            notionalFilter);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        ExchangeSymbolInfo info = CreateSut();

        info.Symbol.Should().Be(Symbol.Create("BTCUSDT"));
        info.BaseAsset.Should().Be(Asset.Create("BTC"));
        info.QuoteAsset.Should().Be(Asset.Create("USDT"));
        info.Status.IsTradable.Should().BeTrue();
        info.IsSpotTradingAllowed.Should().BeTrue();
    }

    [Fact]
    public void Create_WithNegativeBaseAssetPrecision_Throws()
    {
        Action act = () => ExchangeSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), -1,
            Asset.Create("USDT"), 2, true, null, null, null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeQuoteAssetPrecision_Throws()
    {
        Action act = () => ExchangeSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), 8,
            Asset.Create("USDT"), -1, true, null, null, null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNoFilters_IsStillValid()
    {
        // A filter type this codebase doesn't parse yet, or a symbol genuinely missing one,
        // must not prevent the rest of the symbol's data from being usable.
        ExchangeSymbolInfo info = CreateSut();

        info.PriceFilter.Should().BeNull();
        info.LotSizeFilter.Should().BeNull();
        info.NotionalFilter.Should().BeNull();
    }

    [Fact]
    public void Create_WithAllFilters_PreservesThem()
    {
        PriceFilter priceFilter = PriceFilter.Create(0.01m, 1000m, 0.01m);
        LotSizeFilter lotSizeFilter = LotSizeFilter.Create(0.001m, 100m, 0.001m);
        NotionalFilter notionalFilter = NotionalFilter.Create(5m, 0m, true, false);

        ExchangeSymbolInfo info = CreateSut(priceFilter, lotSizeFilter, notionalFilter);

        info.PriceFilter.Should().Be(priceFilter);
        info.LotSizeFilter.Should().Be(lotSizeFilter);
        info.NotionalFilter.Should().Be(notionalFilter);
    }
}

using TradingBot.Domain.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesSymbolInfoTests
{
    private static FuturesSymbolInfo CreateSut(
        PriceFilter? priceFilter = null, LotSizeFilter? lotSizeFilter = null,
        LotSizeFilter? marketLotSizeFilter = null, NotionalFilter? minNotionalFilter = null) =>
        FuturesSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), Asset.Create("USDT"), Asset.Create("USDT"),
            pricePrecision: 2, quantityPrecision: 3, priceFilter, lotSizeFilter, marketLotSizeFilter, minNotionalFilter);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        FuturesSymbolInfo info = CreateSut();

        info.Symbol.Should().Be(Symbol.Create("BTCUSDT"));
        info.BaseAsset.Should().Be(Asset.Create("BTC"));
        info.QuoteAsset.Should().Be(Asset.Create("USDT"));
        info.MarginAsset.Should().Be(Asset.Create("USDT"));
        info.Status.IsTradable.Should().BeTrue();
    }

    [Fact]
    public void Create_WithFilters_PopulatesFilters()
    {
        PriceFilter priceFilter = PriceFilter.Create(0.1m, 0m, 0.1m);
        LotSizeFilter lotSizeFilter = LotSizeFilter.Create(0.001m, 0m, 0.001m);
        LotSizeFilter marketLotSizeFilter = LotSizeFilter.Create(0.001m, 100m, 0.001m);
        NotionalFilter minNotionalFilter = NotionalFilter.Create(5m, 0m, false, false);

        FuturesSymbolInfo info = CreateSut(priceFilter, lotSizeFilter, marketLotSizeFilter, minNotionalFilter);

        info.PriceFilter.Should().Be(priceFilter);
        info.LotSizeFilter.Should().Be(lotSizeFilter);
        info.MarketLotSizeFilter.Should().Be(marketLotSizeFilter);
        info.MinNotionalFilter.Should().Be(minNotionalFilter);
    }

    [Fact]
    public void Create_NegativePricePrecision_Throws()
    {
        Action act = () => FuturesSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), Asset.Create("USDT"), Asset.Create("USDT"),
            pricePrecision: -1, quantityPrecision: 3, null, null, null, null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeQuantityPrecision_Throws()
    {
        Action act = () => FuturesSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), Asset.Create("USDT"), Asset.Create("USDT"),
            pricePrecision: 2, quantityPrecision: -1, null, null, null, null);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_ZeroPrecisions_Succeeds()
    {
        FuturesSymbolInfo info = FuturesSymbolInfo.Create(
            Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), Asset.Create("USDT"), Asset.Create("USDT"),
            pricePrecision: 0, quantityPrecision: 0, null, null, null, null);

        info.PricePrecision.Should().Be(0);
        info.QuantityPrecision.Should().Be(0);
    }
}

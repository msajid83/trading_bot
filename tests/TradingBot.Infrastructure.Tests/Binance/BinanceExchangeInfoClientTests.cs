using Microsoft.Extensions.Logging.Abstractions;
using TradingBot.Application.Exchange;
using TradingBot.Domain.Exchange;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Integration tests against the real public Binance <c>exchangeInfo</c> endpoint — see
/// <see cref="BinanceExchangeTimeClientTests"/> for why this uses the real API rather than a
/// fixture.</summary>
public sealed class BinanceExchangeInfoClientTests
{
    private static BinanceExchangeInfoClient CreateSut()
    {
        var httpClient = new HttpClient();
        var executor = new ResilientHttpRequestExecutor(
            httpClient, TimeProvider.System, new RateLimitUsageTracker(),
            NullLogger<ResilientHttpRequestExecutor>.Instance, BinanceRestClientOptions.Default);
        return new BinanceExchangeInfoClient(executor, BinanceRestClientOptions.Default, NullLogger<BinanceExchangeInfoClient>.Instance);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_ReturnsManySymbols()
    {
        var sut = CreateSut();

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);

        info.Symbols.Should().HaveCountGreaterThan(100);
        info.RateLimits.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetExchangeInfoAsync_BtcUsdtHasFullyParsedFilters()
    {
        var sut = CreateSut();

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);
        ExchangeSymbolInfo btcUsdt = info.Symbols.Should().ContainSingle(s => s.Symbol.Value == "BTCUSDT").Subject;

        btcUsdt.PriceFilter.Should().NotBeNull();
        btcUsdt.PriceFilter!.TickSize.Should().BeGreaterThan(0);
        btcUsdt.LotSizeFilter.Should().NotBeNull();
        btcUsdt.LotSizeFilter!.StepSize.Should().BeGreaterThan(0);
        btcUsdt.NotionalFilter.Should().NotBeNull();
        btcUsdt.NotionalFilter!.MinNotional.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_BtcUsdtIsTrading()
    {
        var sut = CreateSut();

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);
        ExchangeSymbolInfo btcUsdt = info.Symbols.Should().ContainSingle(s => s.Symbol.Value == "BTCUSDT").Subject;

        btcUsdt.Status.IsTradable.Should().BeTrue();
        btcUsdt.BaseAsset.Value.Should().Be("BTC");
        btcUsdt.QuoteAsset.Value.Should().Be("USDT");
    }

    [Fact]
    public async Task GetExchangeInfoAsync_EveryRateLimitRuleHasPositiveLimitAndIntervalNum()
    {
        var sut = CreateSut();

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);

        info.RateLimits.Should().OnlyContain(r => r.Limit > 0 && r.IntervalNum > 0);
    }

    [Fact]
    public async Task GetExchangeInfoAsync_BtcUsdtPriceFilterAcceptsAPlausiblePrice()
    {
        var sut = CreateSut();

        ExchangeInformation info = await sut.GetExchangeInfoAsync(CancellationToken.None);
        ExchangeSymbolInfo btcUsdt = info.Symbols.Should().ContainSingle(s => s.Symbol.Value == "BTCUSDT").Subject;
        PriceFilter priceFilter = btcUsdt.PriceFilter!;

        decimal alignedPrice = priceFilter.MinPrice + priceFilter.TickSize * 1000;

        priceFilter.IsPriceValid(alignedPrice).Should().BeTrue();
    }
}

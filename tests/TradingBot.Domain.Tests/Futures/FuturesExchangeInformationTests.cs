using TradingBot.Domain.Exchange;
using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FuturesExchangeInformationTests
{
    private static readonly Instant ServerTime = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    private static FuturesSymbolInfo SampleSymbol() => FuturesSymbolInfo.Create(
        Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), Asset.Create("USDT"), Asset.Create("USDT"),
        2, 3, null, null, null, null);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        List<RateLimitRule> rateLimits = [RateLimitRule.Create("REQUEST_WEIGHT", "MINUTE", 1, 2400)];
        List<FuturesSymbolInfo> symbols = [SampleSymbol()];

        FuturesExchangeInformation info = FuturesExchangeInformation.Create(ServerTime, rateLimits, symbols);

        info.ServerTimeUtc.Should().Be(ServerTime);
        info.RateLimits.Should().BeEquivalentTo(rateLimits);
        info.Symbols.Should().BeEquivalentTo(symbols);
    }

    [Fact]
    public void Create_NullRateLimits_Throws()
    {
        Action act = () => FuturesExchangeInformation.Create(ServerTime, null!, [SampleSymbol()]);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_NullSymbols_Throws()
    {
        Action act = () => FuturesExchangeInformation.Create(ServerTime, [], null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_EmptyCollections_Succeeds()
    {
        FuturesExchangeInformation info = FuturesExchangeInformation.Create(ServerTime, [], []);

        info.RateLimits.Should().BeEmpty();
        info.Symbols.Should().BeEmpty();
    }
}

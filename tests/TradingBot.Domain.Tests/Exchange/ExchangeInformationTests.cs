using TradingBot.Domain.Exchange;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Exchange;

public sealed class ExchangeInformationTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static ExchangeSymbolInfo SampleSymbol() => ExchangeSymbolInfo.Create(
        Symbol.Create("BTCUSDT"), SymbolTradingStatus.Trading, Asset.Create("BTC"), 8,
        Asset.Create("USDT"), 2, true, null, null, null);

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        Instant now = Now();
        RateLimitRule rule = RateLimitRule.Create("REQUEST_WEIGHT", "MINUTE", 1, 1200);
        ExchangeSymbolInfo symbol = SampleSymbol();

        ExchangeInformation info = ExchangeInformation.Create("UTC", now, [rule], [symbol]);

        info.Timezone.Should().Be("UTC");
        info.ServerTimeUtc.Should().Be(now);
        info.RateLimits.Should().ContainSingle().Which.Should().Be(rule);
        info.Symbols.Should().ContainSingle().Which.Should().Be(symbol);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankTimezone_Throws(string? timezone)
    {
        Action act = () => ExchangeInformation.Create(timezone!, Now(), [], []);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNullRateLimits_Throws()
    {
        Action act = () => ExchangeInformation.Create("UTC", Now(), null!, []);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithNullSymbols_Throws()
    {
        Action act = () => ExchangeInformation.Create("UTC", Now(), [], null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Create_WithEmptyCollections_IsValid()
    {
        ExchangeInformation info = ExchangeInformation.Create("UTC", Now(), [], []);

        info.RateLimits.Should().BeEmpty();
        info.Symbols.Should().BeEmpty();
    }
}

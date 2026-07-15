using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class FundingRateEventTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    [Fact]
    public void Create_PositiveFundingRate_PopulatesFields()
    {
        FundingRateEvent evt = FundingRateEvent.Create(BtcUsdt, 0.0001m, Now);

        evt.Symbol.Should().Be(BtcUsdt);
        evt.FundingRate.Should().Be(0.0001m);
        evt.FundingTimeUtc.Should().Be(Now);
    }

    [Fact]
    public void Create_NegativeFundingRate_Succeeds()
    {
        FundingRateEvent evt = FundingRateEvent.Create(BtcUsdt, -0.0075m, Now);

        evt.FundingRate.Should().Be(-0.0075m);
    }

    [Fact]
    public void Create_ZeroFundingRate_Succeeds()
    {
        FundingRateEvent evt = FundingRateEvent.Create(BtcUsdt, 0m, Now);

        evt.FundingRate.Should().Be(0m);
    }
}

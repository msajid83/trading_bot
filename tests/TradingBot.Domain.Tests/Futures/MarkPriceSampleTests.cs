using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class MarkPriceSampleTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        MarkPriceSample sample = MarkPriceSample.Create(BtcUsdt, 50_000m, 49_990m, 0m, 0.0001m, Now, Now);

        sample.Symbol.Should().Be(BtcUsdt);
        sample.MarkPrice.Should().Be(50_000m);
        sample.IndexPrice.Should().Be(49_990m);
        sample.LastFundingRate.Should().Be(0.0001m);
    }

    [Fact]
    public void Create_NegativeFundingRate_Succeeds()
    {
        MarkPriceSample sample = MarkPriceSample.Create(BtcUsdt, 50_000m, 49_990m, 0m, -0.0025m, Now, Now);

        sample.LastFundingRate.Should().Be(-0.0025m);
    }

    [Fact]
    public void Create_NegativeMarkPrice_Throws()
    {
        Action act = () => MarkPriceSample.Create(BtcUsdt, -1m, 49_990m, 0m, 0m, Now, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_NegativeIndexPrice_Throws()
    {
        Action act = () => MarkPriceSample.Create(BtcUsdt, 50_000m, -1m, 0m, 0m, Now, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_ZeroEstimatedSettlePrice_Succeeds()
    {
        MarkPriceSample sample = MarkPriceSample.Create(BtcUsdt, 50_000m, 49_990m, 0m, 0m, Now, Now);

        sample.EstimatedSettlePrice.Should().Be(0m);
    }
}

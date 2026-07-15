using TradingBot.Domain.Futures;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Futures;

public sealed class OpenInterestSampleTests
{
    private static readonly Instant Now = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    [Fact]
    public void Create_WithValidArguments_PopulatesFields()
    {
        OpenInterestSample sample = OpenInterestSample.Create(BtcUsdt, 12_345.678m, Now);

        sample.Symbol.Should().Be(BtcUsdt);
        sample.OpenInterestContracts.Should().Be(12_345.678m);
        sample.ObservedAtUtc.Should().Be(Now);
    }

    [Fact]
    public void Create_ZeroOpenInterest_Succeeds()
    {
        OpenInterestSample sample = OpenInterestSample.Create(BtcUsdt, 0m, Now);

        sample.OpenInterestContracts.Should().Be(0m);
    }

    [Fact]
    public void Create_NegativeOpenInterest_Throws()
    {
        Action act = () => OpenInterestSample.Create(BtcUsdt, -1m, Now);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}

using TradingBot.Domain.Signals;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalWeightProfileTests
{
    private static readonly SignalSourceId Rsi14 = SignalSourceId.Create("RSI-14");

    [Fact]
    public void GetWeight_WithOverride_ReturnsTheOverride()
    {
        SignalWeightProfile profile = SignalWeightProfile.Create(new Dictionary<SignalSourceId, decimal> { [Rsi14] = 5m });

        profile.GetWeight(Rsi14, defaultWeight: 1m).Should().Be(5m);
    }

    [Fact]
    public void GetWeight_WithoutOverride_ReturnsTheDefault()
    {
        SignalWeightProfile profile = SignalWeightProfile.Create(new Dictionary<SignalSourceId, decimal>());

        profile.GetWeight(Rsi14, defaultWeight: 1m).Should().Be(1m);
    }

    [Fact]
    public void Empty_HasNoOverrides()
    {
        SignalWeightProfile.Empty.GetWeight(Rsi14, defaultWeight: 3m).Should().Be(3m);
    }

    [Fact]
    public void Create_WithNegativeWeight_Throws()
    {
        Action act = () => SignalWeightProfile.Create(new Dictionary<SignalSourceId, decimal> { [Rsi14] = -1m });

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithZeroWeight_Succeeds()
    {
        // A zero override is a valid way to disable a source without unregistering it.
        SignalWeightProfile profile = SignalWeightProfile.Create(new Dictionary<SignalSourceId, decimal> { [Rsi14] = 0m });

        profile.GetWeight(Rsi14, defaultWeight: 1m).Should().Be(0m);
    }

    [Fact]
    public void Create_WithNullOverrides_Throws()
    {
        Action act = () => SignalWeightProfile.Create(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}

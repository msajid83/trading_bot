using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Signals;

public sealed class CompositeScoreCalculatorTests
{
    private static readonly SignalSourceId SourceA = SignalSourceId.Create("SourceA");
    private static readonly SignalSourceId SourceB = SignalSourceId.Create("SourceB");
    private static readonly SignalSourceId Unregistered = SignalSourceId.Create("Unregistered");

    private static Instant At(int seconds) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddSeconds(seconds));

    private static SignalReading Reading(SignalSourceId sourceId, decimal score, decimal confidence, int observedAtSeconds = 0) =>
        SignalReading.Create(sourceId, score, Percentage.Create(confidence), At(observedAtSeconds), "rationale");

    private static Dictionary<SignalSourceId, SignalSourceDefinition> Definitions() =>
        new()
        {
            [SourceA] = SignalSourceDefinition.Create(SourceA, "Source A", SignalCategory.Momentum, defaultWeight: 1m),
            [SourceB] = SignalSourceDefinition.Create(SourceB, "Source B", SignalCategory.Trend, defaultWeight: 2m),
        };

    [Fact]
    public void Calculate_KnownReadings_ComputesExpectedWeightedAverage()
    {
        List<SignalReading> readings = [Reading(SourceA, 1m, 1m), Reading(SourceB, -0.5m, 0.5m)];

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        // A: weight 1 * confidence 1 = effectiveWeight 1, contribution 1*1=1
        // B: weight 2 * confidence 0.5 = effectiveWeight 1, contribution -0.5*1=-0.5
        // value = (1 + -0.5) / (1 + 1) = 0.25
        result.Value.Should().Be(0.25m);
        result.Direction.Should().Be(SignalDirection.Bullish);
        result.Contributions.Should().OnlyContain(c => c.Included);
    }

    [Fact]
    public void Calculate_InvalidatedReading_IsExcluded()
    {
        List<SignalReading> readings = [Reading(SourceA, 1m, 1m).WithInvalidation("swing broke")];

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        result.Value.Should().Be(0m);
        result.Direction.Should().Be(SignalDirection.Neutral);
        result.Contributions.Should().ContainSingle(c => !c.Included && c.ExclusionReason!.Contains("invalidated"));
    }

    [Fact]
    public void Calculate_StaleReading_IsExcluded()
    {
        List<SignalReading> readings = [Reading(SourceA, 1m, 1m, observedAtSeconds: 0)];

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), SignalWeightProfile.Empty, nowUtc: At(10), maxAge: TimeSpan.FromSeconds(5));

        result.Contributions.Should().ContainSingle(c => !c.Included && c.ExclusionReason!.Contains("stale"));
    }

    [Fact]
    public void Calculate_UnregisteredSource_IsExcluded()
    {
        List<SignalReading> readings = [Reading(Unregistered, 1m, 1m)];

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        result.Contributions.Should().ContainSingle(c => !c.Included && c.ExclusionReason == "Signal source is not registered.");
    }

    [Fact]
    public void Calculate_NoEligibleReadings_ReturnsNeutralZero()
    {
        CompositeScore result = CompositeScoreCalculator.Calculate(
            [], Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        result.Value.Should().Be(0m);
        result.Direction.Should().Be(SignalDirection.Neutral);
        result.Contributions.Should().BeEmpty();
    }

    [Fact]
    public void Calculate_WeightProfileOverride_ChangesTheEffectiveContribution()
    {
        List<SignalReading> readings = [Reading(SourceA, 1m, 1m)];
        SignalWeightProfile weightProfile = SignalWeightProfile.Create(new Dictionary<SignalSourceId, decimal> { [SourceA] = 3m });

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), weightProfile, At(0), TimeSpan.FromSeconds(60));

        result.Contributions.Should().ContainSingle().Which.Weight.Should().Be(3m);
        result.Value.Should().Be(1m);
    }

    [Fact]
    public void Calculate_ValueExactlyAtNeutralThreshold_IsNeutral()
    {
        List<SignalReading> readings = [Reading(SourceA, 0.1m, 1m)];

        CompositeScore result = CompositeScoreCalculator.Calculate(
            readings, Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60), neutralThreshold: 0.1m);

        result.Value.Should().Be(0.1m);
        result.Direction.Should().Be(SignalDirection.Neutral);
    }

    [Fact]
    public void Calculate_WithNullReadings_Throws()
    {
        Action act = () => CompositeScoreCalculator.Calculate(
            null!, Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Calculate_WithNullDefinitions_Throws()
    {
        Action act = () => CompositeScoreCalculator.Calculate(
            [], null!, SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60));

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Calculate_WithNullWeightProfile_Throws()
    {
        Action act = () => CompositeScoreCalculator.Calculate(
            [], Definitions(), null!, At(0), TimeSpan.FromSeconds(60));

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Calculate_WithNonPositiveMaxAge_Throws(int maxAgeSeconds)
    {
        Action act = () => CompositeScoreCalculator.Calculate(
            [], Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(maxAgeSeconds));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Calculate_WithNeutralThresholdOutOfRange_Throws(double neutralThreshold)
    {
        Action act = () => CompositeScoreCalculator.Calculate(
            [], Definitions(), SignalWeightProfile.Empty, At(0), TimeSpan.FromSeconds(60), (decimal)neutralThreshold);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}

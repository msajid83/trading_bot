using TradingBot.Domain.Validation;

namespace TradingBot.Domain.Tests.Validation;

/// <summary>
/// Coverage for <see cref="MonteCarloEngine"/>. Test PnL sequences are deliberately constructed
/// with all-equal values so the bootstrap resample always draws the same figure regardless of
/// which index the seeded <see cref="Random"/> picks — this makes every expected result
/// hand-verifiable exactly, without reimplementing the engine's own random draws in the test.
/// </summary>
public sealed class MonteCarloEngineTests
{
    // ---- Normal: single-trade series is fully deterministic regardless of seed ----

    [Fact]
    public void Simulate_SingleWinningTrade_EveryPathIsIdentical()
    {
        MonteCarloResult result = MonteCarloEngine.Simulate([100m], initialEquity: 1000m, simulationCount: 5, seed: 42);

        result.SimulationCount.Should().Be(5);
        result.FinalEquityP5.Should().Be(1100m);
        result.FinalEquityP50.Should().Be(1100m);
        result.FinalEquityP95.Should().Be(1100m);
        result.MaxDrawdownP5.Should().Be(0m, "equity only ever rises, so peak always equals equity");
        result.MaxDrawdownP50.Should().Be(0m);
        result.MaxDrawdownP95.Should().Be(0m);
    }

    [Fact]
    public void Simulate_SingleLosingTrade_ProducesExactDrawdown()
    {
        MonteCarloResult result = MonteCarloEngine.Simulate([-50m], initialEquity: 1000m, simulationCount: 5, seed: 1);

        result.FinalEquityP50.Should().Be(950m);
        result.MaxDrawdownP50.Should().Be(0.05m, "peak stays at the initial 1000, trough is 950: (1000-950)/1000");
    }

    // ---- Boundary: two equal-valued trades, single simulation ----

    [Fact]
    public void Simulate_TwoEqualTrades_AggregatesBothDraws()
    {
        MonteCarloResult result = MonteCarloEngine.Simulate([10m, 10m], initialEquity: 1000m, simulationCount: 10, seed: 7);

        result.FinalEquityP5.Should().Be(1020m);
        result.FinalEquityP50.Should().Be(1020m);
        result.FinalEquityP95.Should().Be(1020m);
        result.MaxDrawdownP50.Should().Be(0m);
    }

    // ---- Failure ----

    [Fact]
    public void Simulate_EmptyTradePnLs_Throws()
    {
        Action act = () => MonteCarloEngine.Simulate([], initialEquity: 1000m, simulationCount: 10, seed: 1);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Simulate_ZeroSimulationCount_Throws()
    {
        Action act = () => MonteCarloEngine.Simulate([10m], initialEquity: 1000m, simulationCount: 0, seed: 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Simulate_NegativeInitialEquity_Throws()
    {
        Action act = () => MonteCarloEngine.Simulate([10m], initialEquity: -1m, simulationCount: 10, seed: 1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Simulate_NullTradePnLs_Throws()
    {
        Action act = () => MonteCarloEngine.Simulate(null!, initialEquity: 1000m, simulationCount: 10, seed: 1);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Reproducibility / recovery ----

    [Fact]
    public void Simulate_SameSeedTwice_ProducesEquivalentResults()
    {
        decimal[] pnls = [10m, -5m, 20m, -8m, 3m];

        MonteCarloResult first = MonteCarloEngine.Simulate(pnls, initialEquity: 1000m, simulationCount: 200, seed: 99);
        MonteCarloResult second = MonteCarloEngine.Simulate(pnls, initialEquity: 1000m, simulationCount: 200, seed: 99);

        first.Should().BeEquivalentTo(second);
    }

    // ---- Concurrency ----

    [Fact]
    public void Simulate_ManyParallelCallsWithSameSeed_AllProduceEquivalentResults()
    {
        decimal[] pnls = [10m, -5m, 20m, -8m, 3m];
        var results = new MonteCarloResult[20];

        Parallel.For(0, 20, i => results[i] = MonteCarloEngine.Simulate(pnls, initialEquity: 1000m, simulationCount: 200, seed: 99));

        results.Should().AllSatisfy(r => r.Should().BeEquivalentTo(results[0]));
    }
}

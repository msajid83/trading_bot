using TradingBot.Domain.Signals;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalRegistryTests
{
    private static SignalSourceDefinition Definition(string id, SignalCategory category = SignalCategory.Momentum, decimal weight = 1m) =>
        SignalSourceDefinition.Create(SignalSourceId.Create(id), id, category, weight);

    [Fact]
    public void Register_NewDefinition_CanBeRetrieved()
    {
        var registry = new SignalRegistry();
        SignalSourceDefinition definition = Definition("RSI-14");

        registry.Register(definition);

        registry.TryGetDefinition(definition.Id).Should().Be(definition);
    }

    [Fact]
    public void Register_DuplicateId_Throws()
    {
        var registry = new SignalRegistry();
        registry.Register(Definition("RSI-14"));

        Action act = () => registry.Register(Definition("RSI-14"));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TryGetDefinition_UnknownId_ReturnsNull()
    {
        var registry = new SignalRegistry();

        registry.TryGetDefinition(SignalSourceId.Create("Unknown")).Should().BeNull();
    }

    [Fact]
    public void Definitions_ReturnsEveryRegisteredDefinition()
    {
        var registry = new SignalRegistry();
        registry.Register(Definition("RSI-14"));
        registry.Register(Definition("MACD"));

        registry.Definitions.Should().HaveCount(2);
    }

    [Fact]
    public void Snapshot_ReturnsAPointInTimeCopyUnaffectedByLaterRegistrations()
    {
        var registry = new SignalRegistry();
        registry.Register(Definition("RSI-14"));

        IReadOnlyDictionary<SignalSourceId, SignalSourceDefinition> snapshot = registry.Snapshot();
        registry.Register(Definition("MACD"));

        snapshot.Should().HaveCount(1);
    }

    [Fact]
    public void Register_WithNullDefinition_Throws()
    {
        var registry = new SignalRegistry();

        Action act = () => registry.Register(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Register_ConcurrentDistinctIds_AllSucceedWithNoLostRegistrations()
    {
        var registry = new SignalRegistry();
        var tasks = Enumerable.Range(0, 100).Select(i => Task.Run(() => registry.Register(Definition($"Source-{i}"))));

        await Task.WhenAll(tasks);

        registry.Definitions.Should().HaveCount(100);
    }
}

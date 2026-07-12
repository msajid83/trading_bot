using TradingBot.Domain.Candles;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Candles;

public sealed class SymbolQuarantineStateTests
{
    private static readonly Symbol BtcUsdt = Symbol.Create("BTCUSDT");

    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithNonPositiveThreshold_Throws(int maxConsecutiveFailures)
    {
        Action act = () => SymbolQuarantineState.Create(BtcUsdt, maxConsecutiveFailures);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_StartsNotQuarantined()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 3);

        state.IsQuarantined.Should().BeFalse();
        state.ConsecutiveFailureCount.Should().Be(0);
    }

    [Fact]
    public void RecordFailure_BelowThreshold_StaysNotQuarantined()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 3);

        state.RecordFailure("bad data", At(0));
        state.RecordFailure("bad data", At(1));

        state.IsQuarantined.Should().BeFalse();
        state.ConsecutiveFailureCount.Should().Be(2);
    }

    [Fact]
    public void RecordFailure_AtThreshold_Quarantines()
    {
        // Authentication-style throttling reused for data quality: repeated failures must lock
        // out further processing, not allow unlimited retries.
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 3);

        state.RecordFailure("bad data", At(0));
        state.RecordFailure("bad data", At(1));
        state.RecordFailure("bad data", At(2));

        state.IsQuarantined.Should().BeTrue();
        state.QuarantinedAtUtc.Should().Be(At(2));
        state.QuarantineReason.Should().Contain("bad data");
    }

    [Fact]
    public void RecordSuccess_ResetsTheConsecutiveFailureCounter()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 3);
        state.RecordFailure("bad data", At(0));
        state.RecordFailure("bad data", At(1));

        state.RecordSuccess();

        state.ConsecutiveFailureCount.Should().Be(0);
        state.IsQuarantined.Should().BeFalse();
    }

    [Fact]
    public void RecordSuccess_AfterAlreadyQuarantined_DoesNotAutoClearQuarantine()
    {
        // Fail-closed: quarantine must not clear itself on a single subsequent good data point.
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 2);
        state.RecordFailure("bad data", At(0));
        state.RecordFailure("bad data", At(1));

        state.RecordSuccess();

        state.IsQuarantined.Should().BeTrue();
    }

    [Fact]
    public void Reset_ClearsQuarantineAndFailureCount()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 2);
        state.RecordFailure("bad data", At(0));
        state.RecordFailure("bad data", At(1));

        state.Reset();

        state.IsQuarantined.Should().BeFalse();
        state.ConsecutiveFailureCount.Should().Be(0);
        state.QuarantinedAtUtc.Should().BeNull();
        state.QuarantineReason.Should().BeNull();
    }

    [Fact]
    public void RecordFailure_WithNullOrWhitespaceReason_Throws()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 3);

        Action act = () => state.RecordFailure(" ", At(0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task RecordFailure_ConcurrentCallsAtExactlyTheThreshold_QuarantinesExactlyOnce()
    {
        SymbolQuarantineState state = SymbolQuarantineState.Create(BtcUsdt, 50);

        var tasks = Enumerable.Range(0, 50).Select(i => Task.Run(() => state.RecordFailure("bad data", At(i))));
        await Task.WhenAll(tasks);

        state.IsQuarantined.Should().BeTrue();
        state.ConsecutiveFailureCount.Should().Be(50);
    }
}

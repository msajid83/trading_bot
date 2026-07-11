using TradingBot.Domain.Primitives;
using TradingBot.Domain.Signals;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Signals;

public sealed class SignalTests
{
    private static Instant At(int hour) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, hour, 0, 0, TimeSpan.Zero));

    private static Signal CreateActiveSignal(Instant? expiresAtUtc = null) =>
        Signal.Create(
            Symbol.Create("BTCUSDT"),
            "RSI-14",
            SignalDirection.Bullish,
            Percentage.Create(0.8m),
            At(0),
            expiresAtUtc);

    [Fact]
    public void Create_StartsActive()
    {
        Signal signal = CreateActiveSignal();

        signal.State.Should().Be(SignalLifecycleState.Active);
        signal.History.Should().BeEmpty();
    }

    [Fact]
    public void Create_WithExpiryAtOrBeforeGeneration_Throws()
    {
        Action act = () => Signal.Create(
            Symbol.Create("BTCUSDT"),
            "RSI-14",
            SignalDirection.Bullish,
            Percentage.Create(0.8m),
            At(1),
            At(1));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Expire_AfterExpiryTime_TransitionsToExpired()
    {
        Signal signal = CreateActiveSignal(expiresAtUtc: At(1));

        signal.Expire(At(2));

        signal.State.Should().Be(SignalLifecycleState.Expired);
    }

    [Fact]
    public void Expire_BeforeExpiryTime_Throws()
    {
        Signal signal = CreateActiveSignal(expiresAtUtc: At(2));

        Action act = () => signal.Expire(At(1));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Expire_WithNoExpirySet_Throws()
    {
        Signal signal = CreateActiveSignal();

        Action act = () => signal.Expire(At(1));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Consume_FromActive_Succeeds()
    {
        Signal signal = CreateActiveSignal();

        signal.Consume(At(1));

        signal.State.Should().Be(SignalLifecycleState.Consumed);
    }

    [Fact]
    public void Consume_AfterAlreadyConsumed_Throws()
    {
        Signal signal = CreateActiveSignal();
        signal.Consume(At(1));

        Action act = () => signal.Consume(At(2));

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Supersede_FromActive_Succeeds()
    {
        Signal signal = CreateActiveSignal();

        signal.Supersede(At(1));

        signal.State.Should().Be(SignalLifecycleState.Superseded);
    }
}

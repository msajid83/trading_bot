using TradingBot.Contracts.Process;

namespace TradingBot.Contracts.Tests.Process;

public sealed class SingleInstanceGuardTests
{
    [Fact]
    public void FirstGuard_WithUniqueName_IsPrimaryInstance()
    {
        using var guard = new SingleInstanceGuard($"TradingBotTests_{Guid.NewGuid():N}");

        guard.IsPrimaryInstance.Should().BeTrue();
    }

    [Fact]
    public void SecondGuard_WithSameName_IsNotPrimaryInstance()
    {
        string name = $"TradingBotTests_{Guid.NewGuid():N}";
        using var first = new SingleInstanceGuard(name);

        using var second = new SingleInstanceGuard(name);

        second.IsPrimaryInstance.Should().BeFalse();
    }

    [Fact]
    public void AfterDisposingPrimary_ANewGuardWithSameName_CanBecomePrimary()
    {
        // Recovery scenario: once the first instance releases the mutex (clean or unclean exit
        // both eventually release an abandoned mutex), a subsequent launch must be able to
        // acquire it rather than being locked out forever.
        string name = $"TradingBotTests_{Guid.NewGuid():N}";
        var first = new SingleInstanceGuard(name);
        first.Dispose();

        using var second = new SingleInstanceGuard(name);

        second.IsPrimaryInstance.Should().BeTrue();
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var guard = new SingleInstanceGuard($"TradingBotTests_{Guid.NewGuid():N}");

        Action act = () =>
        {
            guard.Dispose();
            guard.Dispose();
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void TwoDifferentNames_AreIndependentlyPrimary()
    {
        using var first = new SingleInstanceGuard($"TradingBotTests_A_{Guid.NewGuid():N}");
        using var second = new SingleInstanceGuard($"TradingBotTests_B_{Guid.NewGuid():N}");

        first.IsPrimaryInstance.Should().BeTrue();
        second.IsPrimaryInstance.Should().BeTrue();
    }
}

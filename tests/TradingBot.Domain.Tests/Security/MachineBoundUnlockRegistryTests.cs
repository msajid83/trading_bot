using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class MachineBoundUnlockRegistryTests
{
    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);
    private const string MachineA = "machine-a-hash";

    // ---- Normal ----

    [Fact]
    public void Issue_NoExistingGrant_Succeeds()
    {
        var registry = new MachineBoundUnlockRegistry();

        MachineBoundUnlock unlock = registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        registry.Current.Should().Be(unlock);
        registry.IsCurrentlyUnlocked(MachineA, At(1)).Should().BeTrue();
    }

    [Fact]
    public void Revoke_ActiveGrant_EndsUnlockAndUpdatesHistory()
    {
        var registry = new MachineBoundUnlockRegistry();
        registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        registry.Revoke("Safety trip.", At(5));

        registry.IsCurrentlyUnlocked(MachineA, At(6)).Should().BeFalse();
        registry.History.Should().ContainSingle(u => u.IsRevoked);
    }

    [Fact]
    public void Issue_AfterPriorGrantExplicitlyRevoked_Succeeds()
    {
        var registry = new MachineBoundUnlockRegistry();
        registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "First.", At(0));
        registry.Revoke("Ended early.", At(5));

        MachineBoundUnlock second = registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Second.", At(6));

        registry.Current.Should().Be(second);
        registry.History.Should().HaveCount(2);
    }

    // ---- Boundary ----

    [Fact]
    public void Issue_AfterPriorGrantNaturallyExpired_Succeeds()
    {
        var registry = new MachineBoundUnlockRegistry();
        registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(10), "First.", At(0));

        MachineBoundUnlock second = registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(10), "Second.", At(11));

        registry.Current.Should().Be(second);
    }

    [Fact]
    public void IsCurrentlyUnlocked_NoGrantEverIssued_IsFalse()
    {
        var registry = new MachineBoundUnlockRegistry();

        registry.IsCurrentlyUnlocked(MachineA, At(0)).Should().BeFalse();
    }

    // ---- Failure ----

    [Fact]
    public void Issue_WhileActiveGrantStillValid_Throws()
    {
        var registry = new MachineBoundUnlockRegistry();
        registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "First.", At(0));

        Action act = () => registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Second.", At(1));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Revoke_NoActiveGrant_Throws()
    {
        var registry = new MachineBoundUnlockRegistry();

        Action act = () => registry.Revoke("Nothing to revoke.", At(0));

        act.Should().Throw<InvalidOperationException>();
    }

    // ---- Concurrency ----

    [Fact]
    public void Issue_ConcurrentAttempts_OnlyOneSucceeds()
    {
        var registry = new MachineBoundUnlockRegistry();
        var results = new bool[20];

        Parallel.For(0, 20, i =>
        {
            try
            {
                registry.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), $"Attempt {i}.", At(0));
                results[i] = true;
            }
            catch (InvalidOperationException)
            {
                results[i] = false;
            }
        });

        results.Count(r => r).Should().Be(1, "the registry allows at most one active grant even under concurrent issuance");
    }
}

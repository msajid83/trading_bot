using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class MachineBoundUnlockTests
{
    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(minute));

    private static readonly UserIdentity Owner = UserIdentity.Create("S-1-5-21-owner", "Jane", Role.Owner);
    private const string MachineA = "machine-a-hash";
    private const string MachineB = "machine-b-hash";

    // ---- Normal ----

    [Fact]
    public void Issue_ValidInputs_ProducesUnrevokedGrantWithComputedExpiry()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        unlock.IsRevoked.Should().BeFalse();
        unlock.MachineId.Should().Be(MachineA);
        unlock.ExpiresAtUtc.Should().Be(At(60));
    }

    [Fact]
    public void IsValid_SameMachineBeforeExpiry_IsTrue()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        unlock.IsValid(MachineA, At(30)).Should().BeTrue();
    }

    [Fact]
    public void Revoke_ActiveGrant_MarksRevokedAndInvalid()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        MachineBoundUnlock revoked = unlock.Revoke("Safety trip.", At(5));

        revoked.IsRevoked.Should().BeTrue();
        revoked.RevocationReason.Should().Be("Safety trip.");
        revoked.IsValid(MachineA, At(5)).Should().BeFalse();
    }

    // ---- Boundary ----

    [Fact]
    public void IsValid_ExactlyAtExpiry_IsTrue()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        unlock.IsValid(MachineA, At(60)).Should().BeTrue("expiry boundary is inclusive");
    }

    [Fact]
    public void IsValid_OneTickAfterExpiry_IsFalse()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        unlock.IsValid(MachineA, At(61)).Should().BeFalse();
    }

    [Fact]
    public void IsValid_DifferentMachine_IsFalse()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        unlock.IsValid(MachineB, At(1)).Should().BeFalse();
    }

    // ---- Failure ----

    [Fact]
    public void Issue_NonPositiveDuration_Throws()
    {
        Action act = () => MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.Zero, "Manual unlock.", At(0));

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Issue_BlankMachineId_Throws()
    {
        Action act = () => MachineBoundUnlock.Issue("   ", Owner, TimeSpan.FromMinutes(1), "Manual unlock.", At(0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Issue_BlankReason_Throws()
    {
        Action act = () => MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(1), "   ", At(0));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Revoke_AlreadyRevoked_Throws()
    {
        MachineBoundUnlock unlock = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));
        MachineBoundUnlock revoked = unlock.Revoke("First revoke.", At(5));

        Action act = () => revoked.Revoke("Second revoke.", At(6));

        act.Should().Throw<InvalidOperationException>();
    }

    // ---- Recovery / immutability ----

    [Fact]
    public void Revoke_DoesNotMutateOriginalInstance()
    {
        MachineBoundUnlock original = MachineBoundUnlock.Issue(MachineA, Owner, TimeSpan.FromMinutes(60), "Manual unlock.", At(0));

        original.Revoke("Safety trip.", At(5));

        original.IsRevoked.Should().BeFalse("Revoke returns a new instance rather than mutating the original");
    }
}

using TradingBot.Application.Security;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Tests.Security;

public sealed class UserDirectoryTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Resolve_UnknownSubject_ReturnsNull()
    {
        var directory = new UserDirectory();

        directory.Resolve("S-1-5-21-unknown").Should().BeNull();
    }

    [Fact]
    public void Assign_ThenResolve_ReturnsAssignedRole()
    {
        var directory = new UserDirectory();

        directory.Assign("S-1-5-21-x", Role.Operator, "owner:jdoe", "Onboarding.", Now());

        directory.Resolve("S-1-5-21-x").Should().Be(Role.Operator);
    }

    [Fact]
    public void Assign_Reassignment_RecordsPreviousRole()
    {
        var directory = new UserDirectory();
        directory.Assign("S-1-5-21-x", Role.Viewer, "owner:jdoe", "Onboarding.", Now());

        UserRoleAssignmentRecord record = directory.Assign("S-1-5-21-x", Role.Operator, "owner:jdoe", "Promotion.", Now());

        record.PreviousRole.Should().Be(Role.Viewer);
        record.NewRole.Should().Be(Role.Operator);
    }

    [Fact]
    public void Assign_FirstAssignment_HasNullPreviousRole()
    {
        var directory = new UserDirectory();

        UserRoleAssignmentRecord record = directory.Assign("S-1-5-21-x", Role.Viewer, "owner:jdoe", "Onboarding.", Now());

        record.PreviousRole.Should().BeNull();
    }

    [Fact]
    public void History_IsAppendOnly()
    {
        var directory = new UserDirectory();

        directory.Assign("S-1-5-21-x", Role.Viewer, "owner:jdoe", "a", Now());
        directory.Assign("S-1-5-21-x", Role.Operator, "owner:jdoe", "b", Now());

        directory.History.Should().HaveCount(2);
    }

    [Fact]
    public void ConcurrentAssignments_ProduceOneRecordPerCall()
    {
        var directory = new UserDirectory();

        Parallel.For(0, 100, i => directory.Assign($"S-1-5-21-{i}", Role.Viewer, "system", "bulk onboarding", Now()));

        directory.History.Should().HaveCount(100);
    }
}

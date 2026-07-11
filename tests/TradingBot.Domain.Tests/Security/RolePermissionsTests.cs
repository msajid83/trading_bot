using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class RolePermissionsTests
{
    [Fact]
    public void Viewer_HasOnlyReadPermissions()
    {
        RolePermissions.For(Role.Viewer).Should().BeEquivalentTo([Permission.ViewDashboard, Permission.ViewAuditLog]);
    }

    [Fact]
    public void Operator_IncludesAllViewerPermissions()
    {
        IReadOnlySet<Permission> viewer = RolePermissions.For(Role.Viewer);
        IReadOnlySet<Permission> operatorRole = RolePermissions.For(Role.Operator);

        viewer.Should().BeSubsetOf(operatorRole);
    }

    [Fact]
    public void Owner_IncludesAllOperatorPermissions()
    {
        IReadOnlySet<Permission> operatorRole = RolePermissions.For(Role.Operator);
        IReadOnlySet<Permission> owner = RolePermissions.For(Role.Owner);

        operatorRole.Should().BeSubsetOf(owner);
    }

    [Theory]
    [InlineData(Permission.ActivateLiveMode)]
    [InlineData(Permission.ChangeRiskSettings)]
    [InlineData(Permission.ManageApiCredentials)]
    [InlineData(Permission.ManageUserRoles)]
    public void OnlyOwnerHolds_DangerousActions(Permission permission)
    {
        RolePermissions.Grants(Role.Viewer, permission).Should().BeFalse();
        RolePermissions.Grants(Role.Operator, permission).Should().BeFalse();
        RolePermissions.Grants(Role.Owner, permission).Should().BeTrue();
    }

    [Fact]
    public void EmergencyStop_IsNotDangerous()
    {
        // A safety action must never be gated behind re-authentication.
        RolePermissions.IsDangerous(Permission.EmergencyStop).Should().BeFalse();
    }

    [Fact]
    public void Operator_CanEmergencyStop()
    {
        RolePermissions.Grants(Role.Operator, Permission.EmergencyStop).Should().BeTrue();
    }

    [Fact]
    public void Viewer_CannotEmergencyStop()
    {
        RolePermissions.Grants(Role.Viewer, Permission.EmergencyStop).Should().BeFalse();
    }

    [Fact]
    public void DangerousActions_AreAllOwnerOnly()
    {
        foreach (Permission dangerous in RolePermissions.DangerousActions)
        {
            RolePermissions.Grants(Role.Owner, dangerous).Should().BeTrue();
            RolePermissions.Grants(Role.Operator, dangerous).Should().BeFalse();
        }
    }
}

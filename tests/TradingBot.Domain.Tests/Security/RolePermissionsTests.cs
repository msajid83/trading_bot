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
    [InlineData(Permission.ApproveTradeIntent)]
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
    public void ManageTradeExecution_IsNotDangerous()
    {
        // Pause/resume/cancel/controlled-close only pause, remove, or reduce existing exposure —
        // none of them commits new capital — so gating them behind re-authentication would only
        // make risk-reducing actions harder to invoke, the same reasoning as EmergencyStop.
        RolePermissions.IsDangerous(Permission.ManageTradeExecution).Should().BeFalse();
    }

    [Fact]
    public void Operator_CanManageTradeExecution()
    {
        RolePermissions.Grants(Role.Operator, Permission.ManageTradeExecution).Should().BeTrue();
    }

    [Fact]
    public void Viewer_CannotManageTradeExecution()
    {
        RolePermissions.Grants(Role.Viewer, Permission.ManageTradeExecution).Should().BeFalse();
    }

    [Fact]
    public void ApproveTradeIntent_IsDangerous()
    {
        // Approving a manual-mode trade commits new real capital — same tier as ActivateLiveMode.
        RolePermissions.IsDangerous(Permission.ApproveTradeIntent).Should().BeTrue();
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

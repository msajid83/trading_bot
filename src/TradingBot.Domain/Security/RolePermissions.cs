namespace TradingBot.Domain.Security;

/// <summary>
/// Fixed, code-defined permission matrix — the authorization equivalent of
/// <c>TradingBot.Domain.Configuration.SafetyCeilings</c>: there is no runtime path that grants a
/// role a permission outside this table.
/// </summary>
public static class RolePermissions
{
    private static readonly Dictionary<Role, IReadOnlySet<Permission>> Matrix = Build();

    /// <summary>Permissions that require a fresh owner re-authentication grant even when the
    /// actor already holds <see cref="Role.Owner"/> — see <see cref="Permission"/>.</summary>
    public static IReadOnlySet<Permission> DangerousActions { get; } = new HashSet<Permission>
    {
        Permission.ActivateLiveMode,
        Permission.ChangeRiskSettings,
        Permission.ManageApiCredentials,
        Permission.ManageUserRoles,
        Permission.ApproveTradeIntent,
    };

    public static IReadOnlySet<Permission> For(Role role) => Matrix[role];

    public static bool Grants(Role role, Permission permission) => Matrix[role].Contains(permission);

    public static bool IsDangerous(Permission permission) => DangerousActions.Contains(permission);

    private static Dictionary<Role, IReadOnlySet<Permission>> Build()
    {
        var viewer = new HashSet<Permission>
        {
            Permission.ViewDashboard,
            Permission.ViewAuditLog,
        };

        var operatorPermissions = new HashSet<Permission>(viewer)
        {
            Permission.ExportConfiguration,
            Permission.ChangeOperatingMode,
            Permission.EmergencyStop,
            Permission.ManageTradeExecution,
        };

        var owner = new HashSet<Permission>(operatorPermissions)
        {
            Permission.ActivateLiveMode,
            Permission.ChangeRiskSettings,
            Permission.ManageApiCredentials,
            Permission.ManageUserRoles,
            Permission.ApproveTradeIntent,
        };

        return new Dictionary<Role, IReadOnlySet<Permission>>
        {
            [Role.Viewer] = viewer,
            [Role.Operator] = operatorPermissions,
            [Role.Owner] = owner,
        };
    }
}

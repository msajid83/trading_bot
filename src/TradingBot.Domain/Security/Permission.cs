namespace TradingBot.Domain.Security;

/// <summary>
/// A gated action in the system. See <see cref="RolePermissions"/> for which
/// <see cref="Role"/> holds which permission, and <see cref="RolePermissions.DangerousActions"/>
/// for the subset that also requires owner re-authentication even when the actor is already an
/// <see cref="Role.Owner"/> (docs_governance/07_UI_UX_Standards.md: "require confirmation and
/// owner re-authentication for dangerous actions").
/// </summary>
// CA1711 (type name ends in "Permission") is a false positive here: this is not a [Flags]
// bitmask type susceptible to the Permission/Flags-suffix confusion the rule targets, and
// "Permission" is the clearest, most standard term for this domain concept.
#pragma warning disable CA1711
public enum Permission
{
    ViewDashboard,
    ViewAuditLog,
    ExportConfiguration,

    /// <summary>Switch between non-live operating modes (Simulation through LiveShadow).</summary>
    ChangeOperatingMode,

    /// <summary>Switch into LiveManual or LiveAutonomous — dangerous.</summary>
    ActivateLiveMode,

    /// <summary>Edit the operator policy override (risk limits, live/futures toggles) —
    /// dangerous.</summary>
    ChangeRiskSettings,

    /// <summary>Store, view metadata for, or delete a vaulted credential — dangerous.</summary>
    ManageApiCredentials,

    /// <summary>Assign or change a user's role — dangerous.</summary>
    ManageUserRoles,

    /// <summary>Halt trading immediately. Deliberately not "dangerous" in the
    /// re-authentication sense — a safety action must never be made harder to invoke.</summary>
    EmergencyStop,
}
#pragma warning restore CA1711

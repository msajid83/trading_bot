using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Application.Security;

/// <summary>
/// The single decision point combining both authorization gates: role-based access control
/// (<c>RolePermissions</c>) and, for dangerous actions, a currently-valid owner
/// re-authentication grant. A caller always gets one <see cref="AuthorizationDecision"/> back
/// rather than having to separately check role and re-authentication and combine the results
/// itself.
/// </summary>
public sealed class AuthorizationService(OwnerReauthenticationService reauthenticationService)
{
    public AuthorizationDecision Authorize(UserIdentity subject, Permission permission, Instant occurredAtUtc)
    {
        if (!RolePermissions.Grants(subject.Role, permission))
        {
            return AuthorizationDecision.Deny(
                subject, permission, $"Role {subject.Role} does not include {permission}.", occurredAtUtc);
        }

        if (RolePermissions.IsDangerous(permission) &&
            !reauthenticationService.HasValidGrant(subject, permission, occurredAtUtc))
        {
            return AuthorizationDecision.Deny(
                subject, permission, $"{permission} requires a current owner re-authentication grant.", occurredAtUtc);
        }

        return AuthorizationDecision.Grant(subject, permission, "Role and re-authentication requirements satisfied.", occurredAtUtc);
    }
}

namespace TradingBot.Domain.Security;

/// <summary>
/// Lifecycle of one owner re-authentication challenge. A challenge starts <see cref="Pending"/>
/// when a dangerous action is attempted, becomes <see cref="Verified"/> (time-boxed grant) on a
/// correct credential re-entry, <see cref="Failed"/> after too many incorrect attempts (the
/// "authentication throttling" requirement from docs_governance/05_Security_Standards.md), or
/// <see cref="Expired"/> if neither happens in time — including a verified grant that has since
/// timed out.
/// </summary>
public enum OwnerReauthenticationState
{
    Pending,
    Verified,
    Failed,
    Expired,
}

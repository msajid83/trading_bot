using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// A time-limited, machine-bound grant of live-trading authority — the stage-37 rollout gate
/// itself. Two independent conditions must both hold for the grant to still be usable:
/// <see cref="ExpiresAtUtc"/> has not passed, and the caller's machine identifier matches
/// <see cref="MachineId"/> exactly. Binding to a specific machine means a stolen or copied
/// configuration cannot activate live trading from a different host; the time limit means an
/// unlock an operator forgot to revoke cannot silently authorize trading indefinitely.
/// Revocation (<see cref="Revoke"/>) is permanent and one-way — there is no "un-revoke," the same
/// convention <see cref="TrustedSigner"/> already established for signer revocation.
/// </summary>
public sealed class MachineBoundUnlock
{
    private MachineBoundUnlock(
        Guid id, string machineId, UserIdentity issuedTo, Instant issuedAtUtc, Instant expiresAtUtc, string reason,
        Instant? revokedAtUtc, string? revocationReason)
    {
        Id = id;
        MachineId = machineId;
        IssuedTo = issuedTo;
        IssuedAtUtc = issuedAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        Reason = reason;
        RevokedAtUtc = revokedAtUtc;
        RevocationReason = revocationReason;
    }

    public Guid Id { get; }

    public string MachineId { get; }

    public UserIdentity IssuedTo { get; }

    public Instant IssuedAtUtc { get; }

    public Instant ExpiresAtUtc { get; }

    public string Reason { get; }

    public Instant? RevokedAtUtc { get; }

    public string? RevocationReason { get; }

    public bool IsRevoked => RevokedAtUtc is not null;

    public static MachineBoundUnlock Issue(string machineId, UserIdentity issuedTo, TimeSpan duration, string reason, Instant issuedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(machineId, nameof(machineId));
        Guard.AgainstNull(issuedTo, nameof(issuedTo));
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), duration, "Value must be strictly positive.");
        }

        Instant expiresAtUtc = Instant.FromUtc(issuedAtUtc.Value + duration);
        return new MachineBoundUnlock(Guid.NewGuid(), machineId, issuedTo, issuedAtUtc, expiresAtUtc, reason, revokedAtUtc: null, revocationReason: null);
    }

    public MachineBoundUnlock Revoke(string reason, Instant revokedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        if (IsRevoked)
        {
            throw new InvalidOperationException($"Unlock {Id} was already revoked at {RevokedAtUtc}.");
        }

        return new MachineBoundUnlock(Id, MachineId, IssuedTo, IssuedAtUtc, ExpiresAtUtc, Reason, revokedAtUtc, reason);
    }

    /// <summary>Both conditions must hold: not revoked/expired, and the caller's machine matches
    /// exactly the machine this grant was issued to.</summary>
    public bool IsValid(string machineId, Instant nowUtc) =>
        !IsRevoked && nowUtc.Value <= ExpiresAtUtc.Value && string.Equals(machineId, MachineId, StringComparison.Ordinal);
}

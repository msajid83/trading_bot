using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// Tracks at most one currently-active <see cref="MachineBoundUnlock"/> at a time, plus its full
/// append-only issue/revoke history — the same "one active grant, permanent audit trail" shape
/// <see cref="TrustedSignerRegistry"/> already established for signer trust. A naturally-expired
/// grant (past <see cref="MachineBoundUnlock.ExpiresAtUtc"/> but never explicitly revoked) does not
/// block issuing a new one — expiry is a passive, time-based fact anyone can observe via
/// <see cref="IsCurrentlyUnlocked"/>, whereas <see cref="Revoke"/> is reserved for an active grant
/// an operator or the automatic-revocation monitor deliberately ends early.
/// </summary>
public sealed class MachineBoundUnlockRegistry
{
    private readonly Lock _lock = new();
    private readonly List<MachineBoundUnlock> _history = [];
    private MachineBoundUnlock? _current;

    public MachineBoundUnlock? Current
    {
        get
        {
            lock (_lock)
            {
                return _current;
            }
        }
    }

    public IReadOnlyList<MachineBoundUnlock> History
    {
        get
        {
            lock (_lock)
            {
                return [.. _history];
            }
        }
    }

    public MachineBoundUnlock Issue(string machineId, UserIdentity issuedTo, TimeSpan duration, string reason, Instant now)
    {
        lock (_lock)
        {
            if (_current is { } existing && existing.IsValid(existing.MachineId, now))
            {
                throw new InvalidOperationException(
                    $"An active unlock ({existing.Id}) already exists and has not expired or been revoked; revoke it before issuing a new one.");
            }

            MachineBoundUnlock unlock = MachineBoundUnlock.Issue(machineId, issuedTo, duration, reason, now);
            _current = unlock;
            _history.Add(unlock);
            return unlock;
        }
    }

    public void Revoke(string reason, Instant now)
    {
        lock (_lock)
        {
            if (_current is not { } existing)
            {
                throw new InvalidOperationException("There is no unlock to revoke.");
            }

            MachineBoundUnlock revoked = existing.Revoke(reason, now);
            _current = revoked;
            _history[^1] = revoked;
        }
    }

    public bool IsCurrentlyUnlocked(string machineId, Instant now)
    {
        lock (_lock)
        {
            return _current?.IsValid(machineId, now) ?? false;
        }
    }
}

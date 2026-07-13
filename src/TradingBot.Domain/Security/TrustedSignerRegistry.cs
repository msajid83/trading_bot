using System.Security.Cryptography;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// The trusted-signer certificate list ADR 0002 and ADR 0018 both deferred to this stage: which
/// public keys the platform accepts a signed strategy manifest or application update package
/// from, and the add/revoke operations an operator uses to rotate a compromised or retired key.
/// Fail-closed by construction — an empty registry trusts nothing, the same "deny by default"
/// posture <c>Application.Security.UserDirectory</c> established for role resolution. Rotation is
/// two explicit, separately audited operations (add the new signer, revoke the old one) rather
/// than an in-place key replacement, so the history always shows exactly which key was trusted at
/// any point in time, never overwriting one signer's record with another's.
/// </summary>
public sealed class TrustedSignerRegistry
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, TrustedSigner> _signers = [];
    private readonly List<TrustedSignerRegistryEvent> _history = [];

    public IReadOnlyList<TrustedSignerRegistryEvent> History
    {
        get
        {
            lock (_lock)
            {
                return [.. _history];
            }
        }
    }

    public IReadOnlyList<TrustedSigner> GetActiveSigners()
    {
        lock (_lock)
        {
            return [.. _signers.Values.Where(s => s.IsActive)];
        }
    }

    public void AddSigner(string signerId, byte[] publicKeyBytes, string label, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(signerId, nameof(signerId));

        lock (_lock)
        {
            if (_signers.ContainsKey(signerId))
            {
                throw new ArgumentException($"A signer with id '{signerId}' is already registered.", nameof(signerId));
            }

            _signers[signerId] = TrustedSigner.Create(signerId, publicKeyBytes, label, occurredAtUtc);
            _history.Add(new TrustedSignerRegistryEvent(
                signerId, TrustedSignerEventType.Added, $"Added signer '{label}'.", occurredAtUtc));
        }
    }

    public void RevokeSigner(string signerId, string reason, Instant occurredAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(signerId, nameof(signerId));
        Guard.AgainstNullOrWhiteSpace(reason, nameof(reason));

        lock (_lock)
        {
            if (!_signers.TryGetValue(signerId, out TrustedSigner? signer))
            {
                throw new KeyNotFoundException($"No signer with id '{signerId}' is registered.");
            }

            if (!signer.IsActive)
            {
                throw new InvalidOperationException($"Signer '{signerId}' is already revoked.");
            }

            _signers[signerId] = signer.Revoke(occurredAtUtc);
            _history.Add(new TrustedSignerRegistryEvent(signerId, TrustedSignerEventType.Revoked, reason, occurredAtUtc));
        }
    }

    /// <summary>Verifies <paramref name="signature"/> over <paramref name="signableContent"/>
    /// against every currently active signer, succeeding if any one of them verifies — the same
    /// "any active trusted key accepts it" model a plain trust store uses, without a full
    /// certificate chain. A revoked signer's key is never consulted, even if it would otherwise
    /// verify — revocation is absolute.</summary>
    public bool VerifySignature(byte[] signableContent, byte[] signature)
    {
        Guard.AgainstNull(signableContent, nameof(signableContent));
        Guard.AgainstNull(signature, nameof(signature));

        foreach (TrustedSigner signer in GetActiveSigners())
        {
            using ECDsa publicKey = ECDsa.Create();
            publicKey.ImportSubjectPublicKeyInfo(signer.PublicKeyBytes, out _);

            if (publicKey.VerifyData(signableContent, signature, HashAlgorithmName.SHA256))
            {
                return true;
            }
        }

        return false;
    }
}

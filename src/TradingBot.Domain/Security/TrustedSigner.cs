using System.Security.Cryptography;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Security;

/// <summary>
/// One public key an operator has explicitly decided to trust for verifying signed artifacts —
/// strategy plugin manifests (<see cref="Strategies.StrategyManifest"/>) or application update
/// packages (<see cref="Updates.UpdatePackageManifest"/>). <see cref="PublicKeyBytes"/> is an
/// exported SubjectPublicKeyInfo blob (<c>ECDsa.ExportSubjectPublicKeyInfo</c>), validated at
/// construction by attempting to re-import it — a malformed key is rejected immediately when an
/// operator adds it, not silently accepted and only discovered broken the first time something
/// tries to verify against it.
/// </summary>
public sealed class TrustedSigner
{
    private TrustedSigner(string signerId, byte[] publicKeyBytes, string label, Instant addedAtUtc, Instant? revokedAtUtc)
    {
        SignerId = signerId;
        PublicKeyBytes = publicKeyBytes;
        Label = label;
        AddedAtUtc = addedAtUtc;
        RevokedAtUtc = revokedAtUtc;
    }

    public string SignerId { get; }

    public byte[] PublicKeyBytes { get; }

    public string Label { get; }

    public Instant AddedAtUtc { get; }

    public Instant? RevokedAtUtc { get; }

    /// <summary>An active signer's key still verifies signatures; a revoked one never does again,
    /// even if the same <see cref="SignerId"/> were somehow re-added (the registry itself
    /// forbids re-adding a revoked id — see <see cref="TrustedSignerRegistry"/>).</summary>
    public bool IsActive => RevokedAtUtc is null;

    public static TrustedSigner Create(string signerId, byte[] publicKeyBytes, string label, Instant addedAtUtc)
    {
        Guard.AgainstNullOrWhiteSpace(signerId, nameof(signerId));
        Guard.AgainstNull(publicKeyBytes, nameof(publicKeyBytes));
        Guard.AgainstNullOrWhiteSpace(label, nameof(label));

        try
        {
            using ECDsa key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKeyBytes, out _);
        }
        catch (CryptographicException ex)
        {
            throw new ArgumentException(
                "Public key bytes are not a valid SubjectPublicKeyInfo-encoded ECDSA key.", nameof(publicKeyBytes), ex);
        }

        return new TrustedSigner(signerId, publicKeyBytes, label, addedAtUtc, revokedAtUtc: null);
    }

    public TrustedSigner Revoke(Instant revokedAtUtc) =>
        new(SignerId, PublicKeyBytes, Label, AddedAtUtc, revokedAtUtc);
}

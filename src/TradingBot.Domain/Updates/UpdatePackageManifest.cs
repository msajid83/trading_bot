using System.Text;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Updates;

/// <summary>
/// A signed declaration for one application update package: version, release notes, and a
/// SHA-256 hash of the actual installer/package file — so the manifest and the bytes it describes
/// cannot be silently mismatched. Signed and verified exactly the way
/// <see cref="Strategies.StrategyManifest"/> already is (ECDSA/SHA-256 over a canonical,
/// length-prefixed field encoding, verified against <see cref="Security.TrustedSignerRegistry"/>'s
/// active signers), reusing the same mechanism for a genuinely different artifact rather than
/// inventing a second signing scheme.
/// </summary>
public sealed class UpdatePackageManifest
{
    private UpdatePackageManifest(Version version, string releaseNotes, string packageSha256, byte[] signature)
    {
        Version = version;
        ReleaseNotes = releaseNotes;
        PackageSha256 = packageSha256;
        Signature = signature;
    }

    public Version Version { get; }

    public string ReleaseNotes { get; }

    /// <summary>Lowercase hex SHA-256 of the update package file this manifest describes.</summary>
    public string PackageSha256 { get; }

    /// <summary>Empty until <see cref="UpdatePackageSigner.Sign"/> populates it.</summary>
    public byte[] Signature { get; }

    public bool IsSigned => Signature.Length > 0;

    public static UpdatePackageManifest CreateUnsigned(Version version, string releaseNotes, string packageSha256)
    {
        Guard.AgainstNull(version, nameof(version));
        Guard.AgainstNullOrWhiteSpace(releaseNotes, nameof(releaseNotes));
        Guard.AgainstNullOrWhiteSpace(packageSha256, nameof(packageSha256));

        if (packageSha256.Length != 64 || !packageSha256.All(Uri.IsHexDigit))
        {
            throw new ArgumentException("Package hash must be a 64-character hex SHA-256 digest.", nameof(packageSha256));
        }

        return new UpdatePackageManifest(version, releaseNotes, packageSha256.ToLowerInvariant(), signature: []);
    }

    public UpdatePackageManifest WithSignature(byte[] signature)
    {
        Guard.AgainstNull(signature, nameof(signature));

        if (signature.Length == 0)
        {
            throw new ArgumentException("Signature must not be empty.", nameof(signature));
        }

        return new UpdatePackageManifest(Version, ReleaseNotes, PackageSha256, signature);
    }

    /// <summary>The exact bytes that are signed and later re-verified, using the same
    /// length-prefixed technique <see cref="Strategies.StrategyManifest.GetSignableContent"/> and
    /// <see cref="Audit.AuditChainHasher"/> both already establish.</summary>
    public byte[] GetSignableContent()
    {
        var builder = new StringBuilder();
        AppendField(builder, Version.ToString());
        AppendField(builder, ReleaseNotes);
        AppendField(builder, PackageSha256);
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static void AppendField(StringBuilder builder, string value)
    {
        int byteLength = Encoding.UTF8.GetByteCount(value);
        builder.Append(byteLength).Append(':').Append(value);
    }
}

using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Updates;

public static class UpdatePackageVerifier
{
    /// <summary>Verifies the manifest's signature against every active signer in
    /// <paramref name="trustedSigners"/>, then that <paramref name="actualPackageSha256"/> (the
    /// hash of the package bytes actually downloaded) matches what the signed manifest declares —
    /// a valid signature over a manifest that names the wrong hash is exactly as untrustworthy as
    /// no signature at all, since it would let a correctly-signed manifest vouch for arbitrary
    /// substituted package bytes.</summary>
    public static bool Verify(UpdatePackageManifest manifest, TrustedSignerRegistry trustedSigners, string actualPackageSha256)
    {
        Guard.AgainstNull(manifest, nameof(manifest));
        Guard.AgainstNull(trustedSigners, nameof(trustedSigners));
        Guard.AgainstNullOrWhiteSpace(actualPackageSha256, nameof(actualPackageSha256));

        if (!manifest.IsSigned)
        {
            return false;
        }

        if (!string.Equals(manifest.PackageSha256, actualPackageSha256, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return trustedSigners.VerifySignature(manifest.GetSignableContent(), manifest.Signature);
    }
}

using System.Security.Cryptography;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Updates;

/// <summary>Produces a signed <see cref="UpdatePackageManifest"/> from an unsigned one — the
/// release process's side of the signature. Never used by the platform itself at runtime (the
/// platform only ever verifies, via <see cref="UpdatePackageVerifier"/>); this exists so signing
/// is implementable and testable without an external tool, mirroring
/// <see cref="Strategies.StrategyManifestSigner"/>.</summary>
public static class UpdatePackageSigner
{
    public static UpdatePackageManifest Sign(UpdatePackageManifest unsignedManifest, ECDsa privateKey)
    {
        Guard.AgainstNull(unsignedManifest, nameof(unsignedManifest));
        Guard.AgainstNull(privateKey, nameof(privateKey));

        byte[] signature = privateKey.SignData(unsignedManifest.GetSignableContent(), HashAlgorithmName.SHA256);
        return unsignedManifest.WithSignature(signature);
    }
}

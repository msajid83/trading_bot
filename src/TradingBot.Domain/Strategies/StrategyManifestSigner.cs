using System.Security.Cryptography;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Strategies;

/// <summary>Produces a signed <see cref="StrategyManifest"/> from an unsigned one — the strategy
/// author's side of the signature. Never used by the platform itself at runtime (the platform only
/// ever verifies, via <see cref="StrategyManifestVerifier"/>); this exists so signing is
/// implementable and testable without an external tool.</summary>
public static class StrategyManifestSigner
{
    public static StrategyManifest Sign(StrategyManifest unsignedManifest, ECDsa privateKey)
    {
        Guard.AgainstNull(unsignedManifest, nameof(unsignedManifest));
        Guard.AgainstNull(privateKey, nameof(privateKey));

        byte[] signature = privateKey.SignData(unsignedManifest.GetSignableContent(), HashAlgorithmName.SHA256);
        return unsignedManifest.WithSignature(signature);
    }
}

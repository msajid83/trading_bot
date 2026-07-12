using System.Security.Cryptography;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Strategies;

/// <summary>Verifies a signed <see cref="StrategyManifest"/> against a public key — the platform
/// side of the signature, used by <see cref="StrategyInstance.Validate"/> before a strategy can
/// leave <see cref="StrategyLifecycleState.Registered"/>.</summary>
public static class StrategyManifestVerifier
{
    public static bool Verify(StrategyManifest manifest, ECDsa publicKey)
    {
        Guard.AgainstNull(manifest, nameof(manifest));
        Guard.AgainstNull(publicKey, nameof(publicKey));

        if (!manifest.IsSigned)
        {
            return false;
        }

        return publicKey.VerifyData(manifest.GetSignableContent(), manifest.Signature, HashAlgorithmName.SHA256);
    }
}

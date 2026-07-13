using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;

namespace TradingBot.Domain.Strategies;

/// <summary>Verifies a signed <see cref="StrategyManifest"/> against a public key — the platform
/// side of the signature, used by <see cref="StrategyInstance"/>'s <c>Validate</c> methods before
/// a strategy can leave <see cref="StrategyLifecycleState.Registered"/>.</summary>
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

    /// <summary>Verifies against <see cref="TrustedSignerRegistry"/>'s active signers instead of a
    /// single caller-supplied key — the trusted-signer-list mechanism ADR 0002/0018 deferred to
    /// this stage.</summary>
    public static bool VerifyAgainstTrustedSigners(StrategyManifest manifest, TrustedSignerRegistry trustedSigners)
    {
        Guard.AgainstNull(manifest, nameof(manifest));
        Guard.AgainstNull(trustedSigners, nameof(trustedSigners));

        return manifest.IsSigned && trustedSigners.VerifySignature(manifest.GetSignableContent(), manifest.Signature);
    }
}

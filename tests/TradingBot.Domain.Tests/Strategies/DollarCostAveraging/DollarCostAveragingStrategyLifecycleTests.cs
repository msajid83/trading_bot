using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.Strategies.DollarCostAveraging;

namespace TradingBot.Domain.Tests.Strategies.DollarCostAveraging;

/// <summary>Proves <see cref="DollarCostAveragingStrategy"/>'s manifest is genuinely compatible
/// with stage 17's signing/lifecycle machinery end to end.</summary>
public sealed class DollarCostAveragingStrategyLifecycleTests
{
    private static Instant At(int minute) => Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    [Fact]
    public void SignedManifest_RunThroughFullLifecycle_ReachesActive()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var strategy = new DollarCostAveragingStrategy();
        StrategyManifest signed = StrategyManifestSigner.Sign(strategy.Manifest, key);

        StrategyInstance instance = StrategyInstance.Register(signed, new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));
        instance.Activate(At(2));

        instance.State.Should().Be(StrategyLifecycleState.Active);
    }

    [Fact]
    public void UnsignedManifest_FailsValidation_TransitionsToRejected()
    {
        using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var strategy = new DollarCostAveragingStrategy();

        StrategyInstance instance = StrategyInstance.Register(strategy.Manifest, new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
    }
}

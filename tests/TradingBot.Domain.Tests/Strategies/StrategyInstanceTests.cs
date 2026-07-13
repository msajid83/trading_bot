using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.Strategies;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.Strategies;

public sealed class StrategyInstanceTests
{
    private static Instant At(int minute) =>
        Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, minute, 0, TimeSpan.Zero));

    private static ECDsa NewKey() => ECDsa.Create(ECCurve.NamedCurves.nistP256);

    private static StrategyManifest SignedManifest(ECDsa key, string parameterName = "Period") =>
        StrategyManifestSigner.Sign(
            StrategyManifest.CreateUnsigned(
                "Test",
                new Version(1, 0),
                "Author",
                "Description",
                [StrategyParameterDefinition.Create(parameterName, StrategyParameterType.WholeNumber, required: false, defaultValue: "14")],
                StrategyCompatibility.Create(new Version(1, 0))),
            key);

    [Fact]
    public void Register_StartsInRegisteredState()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.State.Should().Be(StrategyLifecycleState.Registered);
    }

    [Fact]
    public void Validate_ValidSignatureCompatibleParams_TransitionsToValidated()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.Validate(key, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Validated);
    }

    [Fact]
    public void Validate_InvalidSignature_TransitionsToRejected()
    {
        using ECDsa signingKey = NewKey();
        using ECDsa wrongKey = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(signingKey), new Dictionary<string, string>(), At(0));

        instance.Validate(wrongKey, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
        instance.History.Should().ContainSingle(h => h.Reason!.Contains("signature"));
    }

    [Fact]
    public void Validate_IncompatiblePlatformVersion_TransitionsToRejected()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.Validate(key, new Version(0, 5), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
    }

    [Fact]
    public void Validate_InvalidParameters_TransitionsToRejected()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(
            SignedManifest(key), new Dictionary<string, string> { ["Period"] = "not-a-number" }, At(0));

        instance.Validate(key, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
    }

    [Fact]
    public void Validate_CalledTwice_ThrowsOnSecondCall()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));

        Action act = () => instance.Validate(key, new Version(1, 0), null, At(2));

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void Activate_FromValidated_Succeeds()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));

        instance.Activate(At(2));

        instance.State.Should().Be(StrategyLifecycleState.Active);
    }

    [Fact]
    public void Activate_FromRegistered_Throws()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        Action act = () => instance.Activate(At(1));

        act.Should().Throw<InvalidStateTransitionException>();
    }

    [Fact]
    public void PauseThenResume_FromActive_ReturnsToActive()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));
        instance.Activate(At(2));

        instance.Pause(At(3));
        instance.State.Should().Be(StrategyLifecycleState.Paused);

        instance.Resume(At(4));
        instance.State.Should().Be(StrategyLifecycleState.Active);
    }

    [Fact]
    public void Stop_FromActive_Succeeds()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));
        instance.Activate(At(2));

        instance.Stop(At(3), "Operator stopped it.");

        instance.State.Should().Be(StrategyLifecycleState.Stopped);
    }

    [Fact]
    public void Stop_FromPaused_Succeeds()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));
        instance.Validate(key, new Version(1, 0), null, At(1));
        instance.Activate(At(2));
        instance.Pause(At(3));

        instance.Stop(At(4), "Operator stopped it.");

        instance.State.Should().Be(StrategyLifecycleState.Stopped);
    }

    [Fact]
    public void Register_WithNullManifest_Throws()
    {
        Action act = () => StrategyInstance.Register(null!, new Dictionary<string, string>(), At(0));

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Validate(TrustedSignerRegistry, ...) — stage 35 ----

    [Fact]
    public void Validate_TrustedSignerRegistry_SignedByATrustedSigner_TransitionsToValidated()
    {
        using ECDsa key = NewKey();
        var registry = new TrustedSignerRegistry();
        registry.AddSigner("release-signer", key.ExportSubjectPublicKeyInfo(), "Release signer", At(0));
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.Validate(registry, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Validated);
    }

    [Fact]
    public void Validate_TrustedSignerRegistry_EmptyRegistry_TransitionsToRejected()
    {
        using ECDsa key = NewKey();
        var registry = new TrustedSignerRegistry();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.Validate(registry, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
        instance.History.Should().ContainSingle(h => h.Reason!.Contains("trusted signer"));
    }

    [Fact]
    public void Validate_TrustedSignerRegistry_SignerRevoked_TransitionsToRejected()
    {
        using ECDsa key = NewKey();
        var registry = new TrustedSignerRegistry();
        registry.AddSigner("release-signer", key.ExportSubjectPublicKeyInfo(), "Release signer", At(0));
        registry.RevokeSigner("release-signer", "compromised", At(0));
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        instance.Validate(registry, new Version(1, 0), null, At(1));

        instance.State.Should().Be(StrategyLifecycleState.Rejected);
    }

    [Fact]
    public void Validate_TrustedSignerRegistry_NullRegistry_Throws()
    {
        using ECDsa key = NewKey();
        StrategyInstance instance = StrategyInstance.Register(SignedManifest(key), new Dictionary<string, string>(), At(0));

        Action act = () => instance.Validate((TrustedSignerRegistry)null!, new Version(1, 0), null, At(1));

        act.Should().Throw<ArgumentNullException>();
    }
}

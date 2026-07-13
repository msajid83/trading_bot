using System.Security.Cryptography;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.Security;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// One registered strategy plugin, tracked through <see cref="StrategyLifecycleState"/>.
/// <c>Validate</c> is the gate every instance must pass exactly once: it checks the
/// manifest's signature, its declared platform/symbol compatibility, and its supplied parameter
/// values, transitioning to <see cref="StrategyLifecycleState.Validated"/> only if every check
/// passes — otherwise <see cref="StrategyLifecycleState.Rejected"/>, with the specific reason
/// recorded in the inherited transition history. Because the base
/// <see cref="StateMachineEntity{TState}"/> only allows each state's explicitly declared outgoing
/// transitions, a second call to <c>Validate</c> after the first has already resolved the
/// instance to <see cref="StrategyLifecycleState.Validated"/> or <see cref="StrategyLifecycleState.Rejected"/>
/// fails closed with <see cref="InvalidStateTransitionException"/> rather than silently
/// re-evaluating.
/// </summary>
public sealed class StrategyInstance : StateMachineEntity<StrategyLifecycleState>
{
    private static readonly IReadOnlyDictionary<StrategyLifecycleState, IReadOnlySet<StrategyLifecycleState>> Transitions =
        new Dictionary<StrategyLifecycleState, IReadOnlySet<StrategyLifecycleState>>
        {
            [StrategyLifecycleState.Registered] = new HashSet<StrategyLifecycleState>
            {
                StrategyLifecycleState.Validated,
                StrategyLifecycleState.Rejected,
            },
            [StrategyLifecycleState.Validated] = new HashSet<StrategyLifecycleState>
            {
                StrategyLifecycleState.Active,
                StrategyLifecycleState.Stopped,
            },
            [StrategyLifecycleState.Active] = new HashSet<StrategyLifecycleState>
            {
                StrategyLifecycleState.Paused,
                StrategyLifecycleState.Stopped,
            },
            [StrategyLifecycleState.Paused] = new HashSet<StrategyLifecycleState>
            {
                StrategyLifecycleState.Active,
                StrategyLifecycleState.Stopped,
            },
        };

    private StrategyInstance(StrategyManifest manifest, IReadOnlyDictionary<string, string> parameterValues, Instant registeredAtUtc)
        : base(StrategyLifecycleState.Registered, Transitions)
    {
        Manifest = manifest;
        ParameterValues = parameterValues;
        RegisteredAtUtc = registeredAtUtc;
    }

    public StrategyManifest Manifest { get; }

    public IReadOnlyDictionary<string, string> ParameterValues { get; }

    public Instant RegisteredAtUtc { get; }

    public static StrategyInstance Register(StrategyManifest manifest, IReadOnlyDictionary<string, string> parameterValues, Instant occurredAtUtc)
    {
        Guard.AgainstNull(manifest, nameof(manifest));
        Guard.AgainstNull(parameterValues, nameof(parameterValues));

        return new StrategyInstance(manifest, parameterValues, occurredAtUtc);
    }

    public void Validate(ECDsa publicKey, Version platformVersion, Symbol? symbol, Instant occurredAtUtc) =>
        CompleteValidation(
            StrategyManifestVerifier.Verify(Manifest, publicKey), "Manifest signature verification failed.",
            platformVersion, symbol, occurredAtUtc);

    /// <summary>Validates against <see cref="TrustedSignerRegistry"/>'s active signers instead of
    /// a single caller-supplied key — the trusted-signer-list mechanism ADR 0002/0018 deferred to
    /// stage 35. Every other check (compatibility, parameters) is identical to the single-key
    /// overload.</summary>
    public void Validate(TrustedSignerRegistry trustedSigners, Version platformVersion, Symbol? symbol, Instant occurredAtUtc)
    {
        Guard.AgainstNull(trustedSigners, nameof(trustedSigners));

        CompleteValidation(
            StrategyManifestVerifier.VerifyAgainstTrustedSigners(Manifest, trustedSigners), "Manifest signature is not from a trusted signer.",
            platformVersion, symbol, occurredAtUtc);
    }

    private void CompleteValidation(
        bool signatureVerified, string signatureFailureReason, Version platformVersion, Symbol? symbol, Instant occurredAtUtc)
    {
        if (!signatureVerified)
        {
            TransitionTo(StrategyLifecycleState.Rejected, occurredAtUtc, signatureFailureReason);
            return;
        }

        if (!Manifest.Compatibility.IsCompatibleWith(platformVersion, symbol))
        {
            TransitionTo(StrategyLifecycleState.Rejected, occurredAtUtc, "Strategy is not compatible with the current platform version/symbol.");
            return;
        }

        StrategyParameterValidationResult parameterResult = StrategyParameterValidator.Validate(Manifest.ParameterSchema, ParameterValues);
        if (!parameterResult.IsValid)
        {
            TransitionTo(StrategyLifecycleState.Rejected, occurredAtUtc, $"Parameter validation failed: {string.Join("; ", parameterResult.Errors)}");
            return;
        }

        TransitionTo(StrategyLifecycleState.Validated, occurredAtUtc, "Signature verified, compatible, parameters valid.");
    }

    public void Activate(Instant occurredAtUtc) => TransitionTo(StrategyLifecycleState.Active, occurredAtUtc, "Strategy activated.");

    public void Pause(Instant occurredAtUtc) => TransitionTo(StrategyLifecycleState.Paused, occurredAtUtc, "Strategy paused.");

    public void Resume(Instant occurredAtUtc) => TransitionTo(StrategyLifecycleState.Active, occurredAtUtc, "Strategy resumed.");

    public void Stop(Instant occurredAtUtc, string reason) => TransitionTo(StrategyLifecycleState.Stopped, occurredAtUtc, reason);
}

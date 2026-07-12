using System.Globalization;
using System.Text;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Strategies;

/// <summary>
/// A strategy plugin's signed declaration: identity, parameter schema, and compatibility
/// envelope. <see cref="Signature"/> is verified by <see cref="StrategyManifestVerifier"/> against
/// the strategy author's public key before <see cref="StrategyInstance"/> will move out of
/// <see cref="StrategyLifecycleState.Registered"/> — an unsigned or tampered manifest never
/// reaches a runnable state. This stage implements real cryptographic verification (ECDSA/SHA-256,
/// the same class of mechanism <c>Infrastructure.Binance.BinanceRequestSigner</c> and
/// <c>Audit.AuditChainHasher</c> already use elsewhere in this codebase); the trusted-signer
/// certificate list and rotation process that would let an operator manage *which* public keys are
/// trusted is explicitly deferred to stage 35 ("Security Hardening / SBOM / Signed Plugins" — see
/// ADR 0002), which is where that infrastructure's actual objective lives.
/// </summary>
public sealed class StrategyManifest
{
    private StrategyManifest(
        string name, Version version, string author, string description,
        IReadOnlyList<StrategyParameterDefinition> parameterSchema, StrategyCompatibility compatibility, byte[] signature)
    {
        Name = name;
        Version = version;
        Author = author;
        Description = description;
        ParameterSchema = parameterSchema;
        Compatibility = compatibility;
        Signature = signature;
    }

    public string Name { get; }

    /// <summary>The strategy's own version — distinct from <see cref="StrategyCompatibility"/>'s
    /// platform version range.</summary>
    public Version Version { get; }

    public string Author { get; }

    public string Description { get; }

    public IReadOnlyList<StrategyParameterDefinition> ParameterSchema { get; }

    public StrategyCompatibility Compatibility { get; }

    /// <summary>Empty until <see cref="StrategyManifestSigner.Sign"/> populates it.</summary>
    public byte[] Signature { get; }

    public bool IsSigned => Signature.Length > 0;

    /// <summary>Creates an unsigned manifest — pass to <see cref="StrategyManifestSigner.Sign"/>
    /// to obtain a signed copy via <see cref="WithSignature"/>.</summary>
    public static StrategyManifest CreateUnsigned(
        string name, Version version, string author, string description,
        IReadOnlyList<StrategyParameterDefinition> parameterSchema, StrategyCompatibility compatibility)
    {
        Guard.AgainstNullOrWhiteSpace(name, nameof(name));
        Guard.AgainstNull(version, nameof(version));
        Guard.AgainstNullOrWhiteSpace(author, nameof(author));
        Guard.AgainstNullOrWhiteSpace(description, nameof(description));
        Guard.AgainstNull(parameterSchema, nameof(parameterSchema));
        Guard.AgainstNull(compatibility, nameof(compatibility));

        return new StrategyManifest(name, version, author, description, parameterSchema, compatibility, signature: []);
    }

    public StrategyManifest WithSignature(byte[] signature)
    {
        Guard.AgainstNull(signature, nameof(signature));

        if (signature.Length == 0)
        {
            throw new ArgumentException("Signature must not be empty.", nameof(signature));
        }

        return new StrategyManifest(Name, Version, Author, Description, ParameterSchema, Compatibility, signature);
    }

    /// <summary>The exact bytes that are signed and later re-verified — every field except
    /// <see cref="Signature"/> itself, each length-prefixed before being appended (the same
    /// technique <c>Audit.AuditChainHasher</c> uses) so that no combination of field values can
    /// collide onto the same byte sequence as a different combination.</summary>
    public byte[] GetSignableContent()
    {
        var builder = new StringBuilder();
        AppendField(builder, Name);
        AppendField(builder, Version.ToString());
        AppendField(builder, Author);
        AppendField(builder, Description);
        AppendField(builder, Compatibility.MinimumPlatformVersion.ToString());
        AppendField(builder, Compatibility.MaximumPlatformVersion?.ToString() ?? string.Empty);
        AppendField(builder, string.Join(",", Compatibility.SupportedSymbols.Select(s => s.Value)));
        AppendField(builder, ParameterSchema.Count.ToString(CultureInfo.InvariantCulture));

        foreach (StrategyParameterDefinition parameter in ParameterSchema)
        {
            AppendField(builder, parameter.Name);
            AppendField(builder, parameter.Type.ToString());
            AppendField(builder, parameter.Required.ToString());
            AppendField(builder, parameter.DefaultValue ?? string.Empty);
            AppendField(builder, parameter.MinValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
            AppendField(builder, parameter.MaxValue?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static void AppendField(StringBuilder builder, string value)
    {
        int byteLength = Encoding.UTF8.GetByteCount(value);
        builder.Append(byteLength).Append(':').Append(value);
    }
}

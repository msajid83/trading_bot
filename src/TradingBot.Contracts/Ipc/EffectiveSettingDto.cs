namespace TradingBot.Contracts.Ipc;

/// <summary>One resolved policy field, flattened to strings for the wire — mirrors
/// <c>Application.Configuration.EffectiveSetting{T}</c>, letting an operator see, per
/// docs_governance/07_UI_UX_Standards.md's "show effective setting source" requirement, whether a
/// limit is the built-in default, a mode profile, their own override, or was clamped for safety.</summary>
public sealed record EffectiveSettingDto
{
    public required string Value { get; init; }

    public required string Source { get; init; }
}

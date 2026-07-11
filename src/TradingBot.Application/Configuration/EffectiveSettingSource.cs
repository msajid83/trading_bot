namespace TradingBot.Application.Configuration;

/// <summary>
/// Which profile-inheritance layer supplied a field's effective value. Surfaced to the UI so an
/// operator can see, per docs_governance/07_UI_UX_Standards.md's "show effective setting
/// source" requirement, whether a limit is the conservative built-in default, a mode-specific
/// profile, their own override, or was silently pulled back to a safety ceiling.
/// </summary>
public enum EffectiveSettingSource
{
    BaseDefault,
    ModeProfile,
    UserOverride,

    /// <summary>The merged value from the layers above violated a
    /// <c>TradingBot.Domain.Configuration.SafetyCeilings</c> bound or a cross-field safety rule
    /// (e.g. live trading outside a live mode) and was clamped back to a safe value.</summary>
    ClampedForSafety,
}

using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Deployment;

/// <summary>
/// The stage 40 objective's "supported-Windows validation," runnable in two places for
/// defense-in-depth: the installer's own launch condition blocks installation on an unsupported
/// OS (see <c>installer/TradingBot.Installer</c>), and <c>Service.Program</c> calls this same
/// logic again at process startup — copying files onto an unsupported machine by hand (bypassing
/// the installer entirely) must not silently succeed.
/// </summary>
public static class WindowsSupportValidator
{
    public static WindowsSupportValidationResult Validate(WindowsVersionInfo actual, SupportedWindowsPolicy policy)
    {
        Guard.AgainstNull(actual, nameof(actual));
        Guard.AgainstNull(policy, nameof(policy));

        if (actual.CompareTo(policy.MinimumVersion) < 0)
        {
            return new WindowsSupportValidationResult(
                false,
                $"Windows {actual} is below the minimum supported version {policy.MinimumVersion}.");
        }

        return new WindowsSupportValidationResult(true, $"Windows {actual} meets the minimum supported version {policy.MinimumVersion}.");
    }
}

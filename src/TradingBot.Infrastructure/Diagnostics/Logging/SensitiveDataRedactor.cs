namespace TradingBot.Infrastructure.Diagnostics.Logging;

/// <summary>
/// Name-based (not value-shape-based) detection of log properties that could hold a secret,
/// mirroring <c>TradingBot.Application.Configuration.SecretFreeGuard</c>'s substring list so the
/// two "no credentials in logs / config exports" checks (docs_governance/05_Security_Standards.md)
/// agree on what "looks like a secret" means. Deliberately does not scan property *values* for
/// secret-shaped content (long hex/base64 strings): the audit chain's own
/// <c>EntryHash</c>/<c>PreviousEntryHash</c> fields are exactly that shape and are meant to be
/// visible in logs for diagnosability, so a value-shape heuristic would create false positives
/// on the platform's own tamper-evidence data.
/// </summary>
public static class SensitiveDataRedactor
{
    public const string RedactedValue = "***REDACTED***";

    private static readonly string[] ForbiddenSubstrings =
    [
        "key", "secret", "token", "password", "credential", "apikey", "privatekey",
    ];

    public static bool IsSensitiveName(string propertyName)
    {
        string lowerName = propertyName.ToLowerInvariant();
        return ForbiddenSubstrings.Any(forbidden => lowerName.Contains(forbidden, StringComparison.Ordinal));
    }
}

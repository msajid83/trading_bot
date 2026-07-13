using System.Text.RegularExpressions;

namespace TradingBot.Domain.Security;

/// <summary>
/// Scans arbitrary free text for content shaped like a secret — distinct from
/// <c>Application.Configuration.SecretFreeGuard</c> and
/// <c>Infrastructure.Diagnostics.Logging.SensitiveDataRedactor</c>, both of which check *property
/// names* on structured DTOs. This scanner looks at the *content* of a blob of text (an imported
/// configuration document, a diagnostics bundle payload) that may have no property names at all.
/// Deliberately narrow, low-false-positive patterns only — a PEM header, an AWS-shaped access key
/// id, a Bearer token, or a <c>key</c>/<c>secret</c>/<c>token</c>/<c>password</c>-labelled
/// assignment followed by a non-trivial value — never a bare long hex/base64 string on its own.
/// A bare-hex heuristic would flag this platform's own audit-chain hashes and other
/// legitimately-hex-shaped data as false positives, the exact problem
/// <c>Infrastructure.Diagnostics.Logging.SensitiveDataRedactor</c>'s own doc comment already
/// named and deliberately avoided.
/// </summary>
public static partial class SecretPatternScanner
{
    public static IReadOnlyList<SecretFinding> Scan(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var findings = new List<SecretFinding>();

        AddMatches(findings, PemPrivateKeyPattern(), SecretPatternKind.PemPrivateKey, text);
        AddMatches(findings, AwsAccessKeyIdPattern(), SecretPatternKind.AwsAccessKeyId, text);
        AddMatches(findings, BearerTokenPattern(), SecretPatternKind.BearerToken, text);
        AddMatches(findings, GenericAssignedSecretPattern(), SecretPatternKind.GenericAssignedSecret, text);

        return findings;
    }

    private static void AddMatches(List<SecretFinding> findings, Regex pattern, SecretPatternKind kind, string text)
    {
        foreach (Match match in pattern.Matches(text))
        {
            findings.Add(new SecretFinding(kind, match.Index));
        }
    }

    [GeneratedRegex(@"-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----")]
    private static partial Regex PemPrivateKeyPattern();

    [GeneratedRegex(@"\bAKIA[0-9A-Z]{16}\b")]
    private static partial Regex AwsAccessKeyIdPattern();

    [GeneratedRegex(@"\bBearer\s+[A-Za-z0-9\-_\.]{16,}\b")]
    private static partial Regex BearerTokenPattern();

    [GeneratedRegex(
        @"\b(api[_-]?key|secret|token|password|private[_-]?key)\b\s*[:=]\s*[""']?[A-Za-z0-9+/_\-\.]{8,}[""']?",
        RegexOptions.IgnoreCase)]
    private static partial Regex GenericAssignedSecretPattern();
}

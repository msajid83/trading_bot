namespace TradingBot.Domain.Security;

/// <summary>One place in a scanned text blob that matched a secret-shaped pattern.
/// Deliberately carries only <see cref="Position"/>, never the matched text itself — a finding
/// exists to say "reject this input," not to echo the very secret it detected back into a log or
/// error message.</summary>
public sealed record SecretFinding(SecretPatternKind Kind, int Position);

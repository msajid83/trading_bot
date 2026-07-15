using TradingBot.Application.Security;
using TradingBot.Domain.Security;

namespace TradingBot.EndToEnd.Tests;

/// <summary>Verifies a subject's supplied secret against one fixed correct value per subject —
/// enough to drive a genuine correct/incorrect re-authentication round trip over the wire without
/// touching the real Windows logon (<c>Infrastructure.Security.WindowsLogonOwnerCredentialVerifier</c>,
/// which this environment cannot exercise headlessly).</summary>
internal sealed class FakeOwnerCredentialVerifier : IOwnerCredentialVerifier
{
    private readonly Dictionary<string, string> _correctSecretsBySubjectId = [];

    public void SetCorrectSecret(string subjectId, string secret) => _correctSecretsBySubjectId[subjectId] = secret;

    public Task<bool> VerifyAsync(UserIdentity subject, ReadOnlyMemory<char> suppliedSecret, CancellationToken cancellationToken)
    {
        bool verified = _correctSecretsBySubjectId.TryGetValue(subject.SubjectId, out string? correct) &&
            correct == suppliedSecret.ToString();
        return Task.FromResult(verified);
    }
}

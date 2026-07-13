using TradingBot.Domain.Security;

namespace TradingBot.Domain.Tests.Security;

public sealed class SecretPatternScannerTests
{
    // ---- Normal: each pattern kind detected ----

    [Fact]
    public void Scan_PemPrivateKeyHeader_Detected()
    {
        const string text = "-----BEGIN RSA PRIVATE KEY-----\nMIIBOwIBAAJBAK...\n-----END RSA PRIVATE KEY-----";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().Contain(f => f.Kind == SecretPatternKind.PemPrivateKey);
    }

    [Fact]
    public void Scan_AwsAccessKeyId_Detected()
    {
        const string text = "aws_access_key_id = AKIAIOSFODNN7EXAMPLE";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().Contain(f => f.Kind == SecretPatternKind.AwsAccessKeyId);
    }

    [Fact]
    public void Scan_BearerToken_Detected()
    {
        const string text = "Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().Contain(f => f.Kind == SecretPatternKind.BearerToken);
    }

    [Theory]
    [InlineData("apiKey: sk_live_abcdef1234567890")]
    [InlineData("secret=\"abcdef1234567890\"")]
    [InlineData("password: SuperSecretValue123")]
    public void Scan_LabelledAssignedSecret_Detected(string text)
    {
        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().Contain(f => f.Kind == SecretPatternKind.GenericAssignedSecret);
    }

    // ---- Boundary: no false positives on legitimate hex-shaped platform data ----

    [Fact]
    public void Scan_PlainAuditChainHash_NoFindings()
    {
        // A bare 64-character hex string (exactly the shape of Audit.AuditEntry.EntryHash) must
        // never be flagged on its own — see SecretPatternScanner's own doc comment.
        const string text = "entryHash: 9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a1";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().BeEmpty();
    }

    [Fact]
    public void Scan_EmptyText_NoFindings()
    {
        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(string.Empty);

        findings.Should().BeEmpty();
    }

    [Fact]
    public void Scan_OrdinaryConfigurationJson_NoFindings()
    {
        const string json = /*lang=json,strict*/ """{ "riskPerTradePercent": 1.5, "maxOpenPositions": 3 }""";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(json);

        findings.Should().BeEmpty();
    }

    // ---- Failure ----

    [Fact]
    public void Scan_NullText_Throws()
    {
        Action act = () => SecretPatternScanner.Scan(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    // ---- Recovery: multiple distinct findings in one document ----

    [Fact]
    public void Scan_MultipleSecretsInOneDocument_ReturnsAllOfThem()
    {
        const string text = "apiKey: sk_live_abcdef1234567890\nAuthorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9";

        IReadOnlyList<SecretFinding> findings = SecretPatternScanner.Scan(text);

        findings.Should().HaveCountGreaterThanOrEqualTo(2);
    }
}

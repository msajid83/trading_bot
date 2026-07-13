using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.SupplyChain;

/// <summary>Result of scanning every resolved package for known vulnerabilities.
/// <see cref="HasBlockingFindings"/> is the build-gate signal: any <see cref="VulnerabilitySeverity.High"/>
/// or <see cref="VulnerabilitySeverity.Critical"/> finding should fail a build/release pipeline,
/// the same way <c>TreatWarningsAsErrors</c> already fails the build on a static-analysis
/// violation (ADR 0002).</summary>
public sealed class DependencyScanReport
{
    private DependencyScanReport(Instant generatedAtUtc, IReadOnlyList<VulnerabilityFinding> findings)
    {
        GeneratedAtUtc = generatedAtUtc;
        Findings = findings;
    }

    public Instant GeneratedAtUtc { get; }

    public IReadOnlyList<VulnerabilityFinding> Findings { get; }

    public bool HasBlockingFindings => Findings.Any(f => f.Severity is VulnerabilitySeverity.High or VulnerabilitySeverity.Critical);

    public static DependencyScanReport Create(Instant generatedAtUtc, IReadOnlyList<VulnerabilityFinding> findings)
    {
        Guard.AgainstNull(findings, nameof(findings));
        return new DependencyScanReport(generatedAtUtc, findings);
    }
}

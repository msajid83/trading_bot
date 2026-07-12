namespace TradingBot.Domain.Reconciliation;

/// <summary>The complete result of one <see cref="ReconciliationEngine.Evaluate"/> pass.</summary>
public sealed record ReconciliationReport(IReadOnlyList<ReconciliationMismatch> Mismatches, bool SystemHaltRequired)
{
    public bool IsClean => Mismatches.Count == 0;
}

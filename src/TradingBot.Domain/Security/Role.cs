namespace TradingBot.Domain.Security;

/// <summary>The three roles from docs_governance/01_Product_Vision_and_PRD.md, lowest
/// privilege first.</summary>
public enum Role
{
    Viewer,
    Operator,
    Owner,
}

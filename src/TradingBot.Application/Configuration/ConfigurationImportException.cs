namespace TradingBot.Application.Configuration;

/// <summary>
/// Thrown when an imported configuration document is malformed, contains fields it should not
/// (hostile/unexpected input), or maps to field values a <c>PolicyOverride</c> cannot hold.
/// Per docs_governance/05_Security_Standards.md's "hostile-input treatment for imported
/// settings", an import failure must reject the whole document rather than partially apply it.
/// </summary>
public sealed class ConfigurationImportException : Exception
{
    public ConfigurationImportException(string message)
        : base(message)
    {
    }

    public ConfigurationImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

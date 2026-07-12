using Serilog.Core;
using Serilog.Events;

namespace TradingBot.Infrastructure.Diagnostics.Logging;

/// <summary>
/// Runs before every sink (Console, File, Windows Event Log) regardless of which one is
/// configured, so redaction happens exactly once at the source rather than being reimplemented
/// per sink. Any structured log property whose name matches
/// <see cref="SensitiveDataRedactor.IsSensitiveName"/> — i.e. it was passed as a named argument
/// to a <c>LoggerMessage</c>-generated call or via <c>{Property}</c> message template syntax — has
/// its value replaced before the event reaches a sink.
/// </summary>
public sealed class RedactingEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        List<string> sensitiveNames = [.. logEvent.Properties.Keys.Where(SensitiveDataRedactor.IsSensitiveName)];

        foreach (string name in sensitiveNames)
        {
            logEvent.RemovePropertyIfPresent(name);
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty(name, SensitiveDataRedactor.RedactedValue));
        }
    }
}

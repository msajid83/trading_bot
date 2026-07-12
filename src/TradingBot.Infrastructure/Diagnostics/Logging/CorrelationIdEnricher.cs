using Serilog.Core;
using Serilog.Events;
using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Diagnostics.Logging;

/// <summary>
/// Tags every log event emitted while a correlation ID is pushed via
/// <see cref="ICorrelationIdAccessor.Push"/> with a <c>CorrelationId</c> property, without
/// requiring every logging call site to pass it explicitly. Events emitted outside any pushed
/// scope are left untagged rather than stamped with a meaningless placeholder.
/// </summary>
public sealed class CorrelationIdEnricher(ICorrelationIdAccessor correlationIdAccessor) : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (correlationIdAccessor.Current is not { } correlationId)
        {
            return;
        }

        logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty("CorrelationId", correlationId.ToString()));
    }
}

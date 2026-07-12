using TradingBot.Domain.Primitives;

namespace TradingBot.Application.Diagnostics;

/// <summary>Ambient access to the correlation ID of whatever unit of work is currently executing
/// on this logical call context — the same "push a scope, read it from anywhere downstream"
/// pattern as <c>Serilog.Context.LogContext</c> or <c>IHttpContextAccessor</c>. The
/// Infrastructure-layer log enricher reads <see cref="Current"/> so every log line emitted while
/// a scope is pushed is automatically tagged, without threading a parameter through every logging
/// call site.</summary>
public interface ICorrelationIdAccessor
{
    public CorrelationId? Current { get; }

    /// <summary>Establishes <paramref name="correlationId"/> as <see cref="Current"/> for the
    /// duration of the returned scope; disposing restores whatever was current before.</summary>
    public IDisposable Push(CorrelationId correlationId);
}

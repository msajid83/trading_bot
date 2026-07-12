using TradingBot.Application.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Infrastructure.Diagnostics;

/// <summary>
/// <see cref="ICorrelationIdAccessor"/> backed by <see cref="AsyncLocal{T}"/> — the same
/// mechanism ASP.NET Core's <c>IHttpContextAccessor</c> uses, so the current correlation ID
/// flows correctly through <c>await</c> continuations without being threaded as an explicit
/// parameter, while never leaking between logically independent concurrent operations.
/// </summary>
public sealed class AsyncLocalCorrelationIdAccessor : ICorrelationIdAccessor
{
    private readonly AsyncLocal<CorrelationId?> _current = new();

    public CorrelationId? Current => _current.Value;

    public IDisposable Push(CorrelationId correlationId)
    {
        CorrelationId? previous = _current.Value;
        _current.Value = correlationId;
        return new PopScope(this, previous);
    }

    private sealed class PopScope(AsyncLocalCorrelationIdAccessor owner, CorrelationId? previous) : IDisposable
    {
        public void Dispose() => owner._current.Value = previous;
    }
}

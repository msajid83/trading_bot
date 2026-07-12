using Microsoft.Extensions.Logging;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>Minimal <see cref="ILogger{TCategoryName}"/> test double that records each formatted
/// message, so a test can assert "at least N reconnect attempts were logged" without needing a
/// real logging provider.</summary>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    private readonly List<string> _messages = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_lock)
            {
                return [.. _messages];
            }
        }
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (_lock)
        {
            _messages.Add(formatter(state, exception));
        }
    }
}

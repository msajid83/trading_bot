namespace TradingBot.Domain.Primitives;

/// <summary>
/// Base type for exceptions that represent a violated business rule on otherwise
/// structurally-valid data (e.g. an illegal state transition, overfilling an order).
/// Structural argument validation uses the standard .NET argument exceptions instead;
/// see <see cref="Guard"/>.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message)
        : base(message)
    {
    }

    protected DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

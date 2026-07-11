using System.Text.RegularExpressions;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.ValueObjects;

/// <summary>
/// The client-assigned idempotency key attached to every order submission, per the
/// non-negotiable rule "every order submission must be idempotent and reconcilable". Format
/// mirrors Binance's <c>newClientOrderId</c> constraint (1-36 chars from a restricted charset)
/// so a value valid here is guaranteed valid at the exchange boundary too.
/// </summary>
public readonly partial record struct ClientOrderId
{
    private static readonly Regex Pattern = ClientOrderIdPattern();

    private ClientOrderId(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static ClientOrderId Create(string value)
    {
        Guard.AgainstNullOrWhiteSpace(value, nameof(value));

        if (!Pattern.IsMatch(value))
        {
            throw new ArgumentException(
                $"'{value}' is not a valid client order id; expected 1-36 chars matching [A-Za-z0-9_.:/-].",
                nameof(value));
        }

        return new ClientOrderId(value);
    }

    /// <summary>Generates a new, universally-unique client order id.</summary>
    public static ClientOrderId NewId() => Create(Guid.NewGuid().ToString("N"));

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Za-z0-9_.:/-]{1,36}$")]
    private static partial Regex ClientOrderIdPattern();
}

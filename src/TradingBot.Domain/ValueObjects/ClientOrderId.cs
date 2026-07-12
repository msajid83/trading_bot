using System.Text.RegularExpressions;
using TradingBot.Domain.Primitives;
using TradingBot.Domain.TradeIntents;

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

    /// <summary>
    /// Deterministically derives a client order id from a <c>TradeIntents.TradeIntentId</c> and a
    /// zero-based submission attempt number — the idempotency key stage 25's order execution
    /// pipeline needs. Submitting with <paramref name="attempt"/> 0 twice (e.g. because a caller
    /// retried after an ambiguous network failure without knowing whether the first attempt
    /// reached the exchange) produces the *same* id both times, so Binance's own duplicate-
    /// <c>newClientOrderId</c> handling — and this platform's own unknown-state resolution query —
    /// can recognize it as the same logical order rather than accidentally creating a second one.
    /// A genuinely new attempt (e.g. after resolving that the first truly never arrived and
    /// deciding to resubmit) increments <paramref name="attempt"/> to get a distinct id instead of
    /// silently colliding with the abandoned one.
    /// </summary>
    public static ClientOrderId FromTradeIntent(TradeIntentId tradeIntentId, int attempt = 0)
    {
        if (attempt is < 0 or > 99)
        {
            throw new ArgumentOutOfRangeException(nameof(attempt), attempt, "Value must be between 0 and 99 inclusive.");
        }

        string suffix = attempt == 0 ? string.Empty : $"-{attempt}";
        return Create(tradeIntentId.Value.ToString("N") + suffix);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[A-Za-z0-9_.:/-]{1,36}$")]
    private static partial Regex ClientOrderIdPattern();
}

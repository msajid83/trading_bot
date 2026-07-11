namespace TradingBot.Domain.Positions;

// CA1720 (identifier contains type name) fires on Long/Short because they resemble the `long`/
// `short` keywords; "Long"/"Short" is standard trading terminology and the clearer choice here.
#pragma warning disable CA1720
public enum PositionSide
{
    Long,
    Short,
}
#pragma warning restore CA1720

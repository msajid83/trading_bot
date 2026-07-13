using TradingBot.Contracts.Ipc;

namespace TradingBot.Desktop.Charting;

/// <summary>
/// Converts a candle series into pixel-space <see cref="CandleShape"/>s for a fixed-size chart
/// canvas — a pure, hand-written function (no third-party charting library) rather than WPF
/// business logic living in code-behind, matching the coding standards' "no WPF business logic in
/// code-behind" rule by keeping it in a plain, independently testable static class instead.
/// </summary>
public static class ChartRenderer
{
    /// <summary>Fraction of each slot's width the candle body occupies, leaving a visible gap between candles.</summary>
    private const double BodyWidthFraction = 0.6;

    public static IReadOnlyList<CandleShape> BuildCandleShapes(IReadOnlyList<ChartCandleDto> candles, double chartWidth, double chartHeight)
    {
        ArgumentNullException.ThrowIfNull(candles);

        if (candles.Count == 0 || chartWidth <= 0 || chartHeight <= 0)
        {
            return [];
        }

        decimal minLow = candles.Min(c => c.Low);
        decimal maxHigh = candles.Max(c => c.High);
        decimal range = maxHigh - minLow;
        if (range <= 0m)
        {
            // Every bar is perfectly flat (e.g. a single-price test fixture) — avoid a divide by
            // zero rather than special-casing the caller.
            range = 1m;
        }

        double slotWidth = chartWidth / candles.Count;
        double bodyWidth = slotWidth * BodyWidthFraction;

        var shapes = new List<CandleShape>(candles.Count);

        for (int i = 0; i < candles.Count; i++)
        {
            ChartCandleDto candle = candles[i];
            double x = (i * slotWidth) + ((slotWidth - bodyWidth) / 2);

            double PriceToY(decimal price) => chartHeight - (double)((price - minLow) / range * (decimal)chartHeight);

            decimal bodyTopPrice = Math.Max(candle.Open, candle.Close);
            decimal bodyBottomPrice = Math.Min(candle.Open, candle.Close);

            double bodyTopY = PriceToY(bodyTopPrice);
            double bodyBottomY = PriceToY(bodyBottomPrice);
            double wickTopY = PriceToY(candle.High);
            double wickBottomY = PriceToY(candle.Low);

            shapes.Add(new CandleShape(
                X: x,
                Width: bodyWidth,
                WickX: x + (bodyWidth / 2),
                BodyTop: bodyTopY,
                // At least 1px tall so a doji (open == close) still renders as a visible line, not nothing.
                BodyHeight: Math.Max(1.0, bodyBottomY - bodyTopY),
                WickTop: wickTopY,
                WickHeight: Math.Max(0.0, wickBottomY - wickTopY),
                IsBullish: candle.Close >= candle.Open));
        }

        return shapes;
    }
}

namespace TradingBot.Desktop.Charting;

/// <summary>Pixel-space geometry for one candle, ready for direct XAML binding — the ViewModel
/// layer computes this so the view stays pure presentation, no drawing math in code-behind or
/// converters.</summary>
public sealed record CandleShape(
    double X, double Width, double WickX, double BodyTop, double BodyHeight, double WickTop, double WickHeight, bool IsBullish);

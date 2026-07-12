using System.Security.Cryptography;
using System.Text;

namespace TradingBot.Infrastructure.Binance;

/// <summary>
/// Computes the HMAC-SHA256 signature Binance requires on every signed (private) REST request:
/// the hex digest of the exact query string, keyed by the account's API secret. Pure and
/// deterministic — no I/O, no clock — so it is directly unit testable against an independently
/// computed reference digest without needing a live API key.
/// </summary>
internal static class BinanceRequestSigner
{
    public static string Sign(string apiSecret, string queryString)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(apiSecret);
        byte[] messageBytes = Encoding.UTF8.GetBytes(queryString);
        byte[] hash = HMACSHA256.HashData(keyBytes, messageBytes);
        return Convert.ToHexStringLower(hash);
    }
}

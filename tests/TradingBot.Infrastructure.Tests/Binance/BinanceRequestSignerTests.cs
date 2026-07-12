using System.Security.Cryptography;
using System.Text;
using TradingBot.Infrastructure.Binance;

namespace TradingBot.Infrastructure.Tests.Binance;

/// <summary>
/// Verifies <see cref="BinanceRequestSigner"/> against an independently computed reference
/// HMAC-SHA256 digest (using <see cref="HMACSHA256"/> directly, not the production code under
/// test) rather than a hand-transcribed constant — cross-checking two independent computations of
/// the same well-defined algorithm is rigorous without risking a memorization error in a
/// hardcoded expected hex string.
/// </summary>
public sealed class BinanceRequestSignerTests
{
    private static string ReferenceSign(string secret, string message)
    {
        byte[] hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message));
        return Convert.ToHexStringLower(hash);
    }

    [Fact]
    public void Sign_MatchesAnIndependentlyComputedHmacSha256Digest()
    {
        const string secret = "NhqPtmdSJYdKjVHjA7PZj4Mge3R5YNiP1e3UZjInClVN65XAbvqqM6A7H5fATj0j";
        const string query = "symbol=LTCBTC&side=BUY&type=LIMIT&timeInForce=GTC&quantity=1&price=0.1&recvWindow=5000&timestamp=1499827319559";

        string actual = BinanceRequestSigner.Sign(secret, query);

        actual.Should().Be(ReferenceSign(secret, query));
    }

    [Fact]
    public void Sign_IsDeterministic_SameInputsProduceSameSignature()
    {
        string first = BinanceRequestSigner.Sign("secret", "timestamp=1");
        string second = BinanceRequestSigner.Sign("secret", "timestamp=1");

        first.Should().Be(second);
    }

    [Fact]
    public void Sign_DifferentQueryStrings_ProduceDifferentSignatures()
    {
        string first = BinanceRequestSigner.Sign("secret", "timestamp=1");
        string second = BinanceRequestSigner.Sign("secret", "timestamp=2");

        first.Should().NotBe(second);
    }

    [Fact]
    public void Sign_DifferentSecrets_ProduceDifferentSignatures()
    {
        string first = BinanceRequestSigner.Sign("secretA", "timestamp=1");
        string second = BinanceRequestSigner.Sign("secretB", "timestamp=1");

        first.Should().NotBe(second);
    }

    [Fact]
    public void Sign_ProducesA64CharacterLowercaseHexString()
    {
        string signature = BinanceRequestSigner.Sign("secret", "timestamp=1");

        signature.Should().HaveLength(64);
        signature.Should().MatchRegex("^[0-9a-f]{64}$");
    }
}

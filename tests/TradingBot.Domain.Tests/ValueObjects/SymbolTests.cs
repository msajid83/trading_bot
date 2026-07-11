using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class SymbolTests
{
    [Theory]
    [InlineData("BTCUSDT")]
    [InlineData("ethusdt")]
    [InlineData("Bnb")]
    public void Create_WithValidValue_NormalizesToUppercase(string value)
    {
        Symbol symbol = Symbol.Create(value);

        symbol.Value.Should().Be(value.Trim().ToUpperInvariant());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("A")]
    [InlineData("BTC-USDT")]
    [InlineData("THIS-SYMBOL-IS-WAY-TOO-LONG-FOR-BINANCE")]
    public void Create_WithInvalidValue_Throws(string value)
    {
        Action act = () => Symbol.Create(value);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNull_Throws()
    {
        Action act = () => Symbol.Create(null!);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Equality_IsValueBased()
    {
        Symbol.Create("BTCUSDT").Should().Be(Symbol.Create("btcusdt"));
    }
}

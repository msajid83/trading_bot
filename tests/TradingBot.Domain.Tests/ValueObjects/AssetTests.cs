using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class AssetTests
{
    [Fact]
    public void Create_WithValidValue_NormalizesToUppercase()
    {
        Asset.Create("usdt").Value.Should().Be("USDT");
    }

    [Theory]
    [InlineData("")]
    [InlineData("THIS-IS-DEFINITELY-TOO-LONG-FOR-AN-ASSET-TICKER")]
    [InlineData("US DT")]
    public void Create_WithInvalidValue_Throws(string value)
    {
        Action act = () => Asset.Create(value);

        act.Should().Throw<ArgumentException>();
    }
}

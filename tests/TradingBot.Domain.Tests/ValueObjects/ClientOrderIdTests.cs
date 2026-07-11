using TradingBot.Domain.ValueObjects;

namespace TradingBot.Domain.Tests.ValueObjects;

public sealed class ClientOrderIdTests
{
    [Fact]
    public void Create_WithValidValue_Succeeds()
    {
        ClientOrderId.Create("abc-123_XYZ").Value.Should().Be("abc-123_XYZ");
    }

    [Fact]
    public void Create_ExceedingMaxLength_Throws()
    {
        string tooLong = new('a', 37);

        Action act = () => ClientOrderId.Create(tooLong);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithDisallowedCharacters_Throws()
    {
        Action act = () => ClientOrderId.Create("has space");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void NewId_ProducesUniqueValidIds()
    {
        ClientOrderId first = ClientOrderId.NewId();
        ClientOrderId second = ClientOrderId.NewId();

        first.Should().NotBe(second);
    }
}

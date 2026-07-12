using TradingBot.Domain.TradeIntents;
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

    [Fact]
    public void FromTradeIntent_SameIntentAndAttempt_IsDeterministic()
    {
        TradeIntentId intentId = TradeIntentId.NewId();

        ClientOrderId first = ClientOrderId.FromTradeIntent(intentId);
        ClientOrderId second = ClientOrderId.FromTradeIntent(intentId);

        first.Should().Be(second);
    }

    [Fact]
    public void FromTradeIntent_DifferentAttempts_ProduceDifferentIds()
    {
        TradeIntentId intentId = TradeIntentId.NewId();

        ClientOrderId attempt0 = ClientOrderId.FromTradeIntent(intentId, attempt: 0);
        ClientOrderId attempt1 = ClientOrderId.FromTradeIntent(intentId, attempt: 1);

        attempt0.Should().NotBe(attempt1);
    }

    [Fact]
    public void FromTradeIntent_DifferentIntents_ProduceDifferentIds()
    {
        ClientOrderId first = ClientOrderId.FromTradeIntent(TradeIntentId.NewId());
        ClientOrderId second = ClientOrderId.FromTradeIntent(TradeIntentId.NewId());

        first.Should().NotBe(second);
    }

    [Fact]
    public void FromTradeIntent_ResultFitsWithinMaxLength()
    {
        ClientOrderId id = ClientOrderId.FromTradeIntent(TradeIntentId.NewId(), attempt: 99);

        id.Value.Length.Should().BeLessOrEqualTo(36);
    }

    [Fact]
    public void FromTradeIntent_NegativeAttempt_Throws()
    {
        Action act = () => ClientOrderId.FromTradeIntent(TradeIntentId.NewId(), attempt: -1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void FromTradeIntent_AttemptAboveMax_Throws()
    {
        Action act = () => ClientOrderId.FromTradeIntent(TradeIntentId.NewId(), attempt: 100);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}

using TradingBot.Domain.Configuration;

namespace TradingBot.Domain.Tests.Configuration;

public sealed class ConfigurationVersionTests
{
    [Fact]
    public void Initial_IsOne()
    {
        ConfigurationVersion.Initial.Value.Should().Be(1);
    }

    [Fact]
    public void Next_Increments()
    {
        ConfigurationVersion.Initial.Next().Value.Should().Be(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FromValue_WithNonPositiveValue_Throws(int value)
    {
        Action act = () => ConfigurationVersion.FromValue(value);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ComparisonOperators_OrderByValue()
    {
        ConfigurationVersion v1 = ConfigurationVersion.Initial;
        ConfigurationVersion v2 = v1.Next();

        (v1 < v2).Should().BeTrue();
        (v2 > v1).Should().BeTrue();
        (v1 <= v1.Next().Next()).Should().BeTrue();
    }
}

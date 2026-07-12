using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Primitives;

public sealed class CorrelationIdTests
{
    [Fact]
    public void New_ProducesADistinctValueEachCall()
    {
        CorrelationId first = CorrelationId.New();
        CorrelationId second = CorrelationId.New();

        first.Should().NotBe(second);
    }

    [Fact]
    public void From_WithEmptyGuid_Throws()
    {
        Action act = () => CorrelationId.From(Guid.Empty);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void From_RoundTripsTheSameGuid()
    {
        Guid value = Guid.NewGuid();

        CorrelationId correlationId = CorrelationId.From(value);

        correlationId.Value.Should().Be(value);
    }

    [Fact]
    public void TryParse_WithValidGuidText_Succeeds()
    {
        Guid value = Guid.NewGuid();

        bool result = CorrelationId.TryParse(value.ToString(), out CorrelationId parsed);

        result.Should().BeTrue();
        parsed.Value.Should().Be(value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    public void TryParse_WithInvalidText_Fails(string? text)
    {
        bool result = CorrelationId.TryParse(text, out CorrelationId parsed);

        result.Should().BeFalse();
        parsed.Should().Be(default(CorrelationId));
    }

    [Fact]
    public void TryParse_WithEmptyGuidText_Fails()
    {
        bool result = CorrelationId.TryParse(Guid.Empty.ToString(), out _);

        result.Should().BeFalse();
    }

    [Fact]
    public void ToString_ProducesDFormattedGuid()
    {
        Guid value = Guid.NewGuid();
        CorrelationId correlationId = CorrelationId.From(value);

        correlationId.ToString().Should().Be(value.ToString("D"));
    }
}

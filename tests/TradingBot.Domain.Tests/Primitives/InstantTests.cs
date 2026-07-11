using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Primitives;

public sealed class InstantTests
{
    [Fact]
    public void FromUtc_WithZeroOffset_Succeeds()
    {
        DateTimeOffset utcNow = DateTimeOffset.UtcNow;

        Instant instant = Instant.FromUtc(utcNow);

        instant.Value.Should().Be(utcNow);
    }

    [Fact]
    public void FromUtc_WithNonZeroOffset_Throws()
    {
        var withOffset = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(5));

        Action act = () => Instant.FromUtc(withOffset);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ComparisonOperators_OrderInstantsChronologically()
    {
        Instant earlier = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Instant earlierCopy = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Instant later = Instant.FromUtc(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

        (earlier < later).Should().BeTrue();
        (later > earlier).Should().BeTrue();
        (earlier <= earlierCopy).Should().BeTrue();
        (earlier >= earlierCopy).Should().BeTrue();
    }
}

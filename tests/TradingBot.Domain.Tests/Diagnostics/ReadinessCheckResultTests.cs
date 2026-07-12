using TradingBot.Domain.Diagnostics;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Diagnostics;

public sealed class ReadinessCheckResultTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    [Fact]
    public void Create_WithValidArguments_PopulatesAllFields()
    {
        Instant now = Now();

        ReadinessCheckResult result = ReadinessCheckResult.Create("Database", ReadinessStatus.Healthy, "ok", now);

        result.Name.Should().Be("Database");
        result.Status.Should().Be(ReadinessStatus.Healthy);
        result.Detail.Should().Be("ok");
        result.CheckedAtUtc.Should().Be(now);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankName_Throws(string? name)
    {
        Action act = () => ReadinessCheckResult.Create(name!, ReadinessStatus.Healthy, "detail", Now());

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_WithBlankDetail_Throws(string? detail)
    {
        Action act = () => ReadinessCheckResult.Create("Database", ReadinessStatus.Healthy, detail!, Now());

        act.Should().Throw<ArgumentException>();
    }
}

using TradingBot.Domain.Alerts;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Alerts;

public sealed class AlertTests
{
    private static readonly Instant At = Instant.FromUtc(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    // ---- Normal ----

    [Fact]
    public void Create_WithValidInputs_PopulatesEveryProperty()
    {
        Alert alert = Alert.Create(AlertSeverity.Critical, AlertCategory.TradeControl, "dedupe-key", "Title", "Message", At);

        alert.Severity.Should().Be(AlertSeverity.Critical);
        alert.Category.Should().Be(AlertCategory.TradeControl);
        alert.DedupeKey.Should().Be("dedupe-key");
        alert.Title.Should().Be("Title");
        alert.Message.Should().Be("Message");
        alert.OccurredAtUtc.Should().Be(At);
    }

    [Fact]
    public void Create_CalledTwice_AssignsDistinctIds()
    {
        Alert first = Alert.Create(AlertSeverity.Info, AlertCategory.System, "key", "Title", "Message", At);
        Alert second = Alert.Create(AlertSeverity.Info, AlertCategory.System, "key", "Title", "Message", At);

        first.Id.Should().NotBe(second.Id);
    }

    // ---- Boundary/failure ----

    [Theory]
    [InlineData("", "Title", "Message")]
    [InlineData("   ", "Title", "Message")]
    [InlineData("key", "", "Message")]
    [InlineData("key", "   ", "Message")]
    [InlineData("key", "Title", "")]
    [InlineData("key", "Title", "   ")]
    public void Create_WithBlankRequiredField_Throws(string dedupeKey, string title, string message)
    {
        Action act = () => Alert.Create(AlertSeverity.Info, AlertCategory.System, dedupeKey, title, message, At);

        act.Should().Throw<ArgumentException>();
    }
}

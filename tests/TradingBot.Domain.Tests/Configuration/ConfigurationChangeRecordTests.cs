using TradingBot.Domain.Configuration;
using TradingBot.Domain.Primitives;

namespace TradingBot.Domain.Tests.Configuration;

public sealed class ConfigurationChangeRecordTests
{
    private static Instant Now() => Instant.FromUtc(DateTimeOffset.UtcNow);

    private static TradingPolicy SamplePolicy() => TradingPolicy.ConservativeDefault(SafetyCeilings.Default);

    [Fact]
    public void Create_WithBlankChangedBy_Throws()
    {
        Action act = () => ConfigurationChangeRecord.Create(
            ConfigurationVersion.Initial, SamplePolicy(), changedBy: " ", "reason", Now());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_ProducesNonRollbackRecord()
    {
        ConfigurationChangeRecord record = ConfigurationChangeRecord.Create(
            ConfigurationVersion.Initial, SamplePolicy(), "owner:jdoe", "Initial setup.", Now());

        record.RolledBackFromVersion.Should().BeNull();
    }

    [Fact]
    public void CreateRollback_RecordsSourceVersion()
    {
        ConfigurationChangeRecord record = ConfigurationChangeRecord.CreateRollback(
            newVersion: ConfigurationVersion.Initial.Next().Next(),
            rolledBackFromVersion: ConfigurationVersion.Initial,
            SamplePolicy(),
            "owner:jdoe",
            "Reverting a bad change.",
            Now());

        record.RolledBackFromVersion.Should().Be(ConfigurationVersion.Initial);
        record.Version.Should().Be(ConfigurationVersion.Initial.Next().Next());
    }
}

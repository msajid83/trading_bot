using Serilog.Events;
using Serilog.Parsing;
using TradingBot.Infrastructure.Diagnostics.Logging;

namespace TradingBot.Infrastructure.Tests.Diagnostics.Logging;

public sealed class RedactingEnricherTests
{
    private static readonly MessageTemplateParser TemplateParser = new();

    private static LogEvent BuildLogEvent(params (string Name, string Value)[] properties)
    {
        MessageTemplate template = TemplateParser.Parse(
            string.Join(' ', properties.Select(p => $"{{{p.Name}}}")));
        List<LogEventProperty> logEventProperties =
            [.. properties.Select(p => new LogEventProperty(p.Name, new ScalarValue(p.Value)))];

        return new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, template, logEventProperties);
    }

    [Fact]
    public void Enrich_RedactsAPropertyWithASensitiveName()
    {
        LogEvent logEvent = BuildLogEvent(("ApiKey", "super-secret-value"));
        var sut = new RedactingEnricher();

        sut.Enrich(logEvent, new TestPropertyFactory());

        logEvent.Properties["ApiKey"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be(SensitiveDataRedactor.RedactedValue);
    }

    [Fact]
    public void Enrich_LeavesABenignPropertyUntouched()
    {
        LogEvent logEvent = BuildLogEvent(("BotState", "Running"));
        var sut = new RedactingEnricher();

        sut.Enrich(logEvent, new TestPropertyFactory());

        logEvent.Properties["BotState"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be("Running");
    }

    [Fact]
    public void Enrich_RedactsOnlyTheSensitivePropertyAmongMultiple()
    {
        LogEvent logEvent = BuildLogEvent(("ApiSecret", "hunter2"), ("BotState", "Running"));
        var sut = new RedactingEnricher();

        sut.Enrich(logEvent, new TestPropertyFactory());

        logEvent.Properties["ApiSecret"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be(SensitiveDataRedactor.RedactedValue);
        logEvent.Properties["BotState"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be("Running");
    }

    [Fact]
    public void Enrich_DoesNotRedactAnAuditHashLookingValue()
    {
        // Audit chain hashes are hex strings meant to be visible in logs for diagnosability;
        // redaction here is name-based, not shape-based, specifically to avoid this false positive.
        LogEvent logEvent = BuildLogEvent(("EntryHash", new string('a', 64)));
        var sut = new RedactingEnricher();

        sut.Enrich(logEvent, new TestPropertyFactory());

        logEvent.Properties["EntryHash"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be(new string('a', 64));
    }

    private sealed class TestPropertyFactory : Serilog.Core.ILogEventPropertyFactory
    {
        public LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false) =>
            new(name, new ScalarValue(value));
    }
}

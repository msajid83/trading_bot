using Serilog.Events;
using Serilog.Parsing;
using TradingBot.Domain.Primitives;
using TradingBot.Infrastructure.Diagnostics;
using TradingBot.Infrastructure.Diagnostics.Logging;

namespace TradingBot.Infrastructure.Tests.Diagnostics.Logging;

public sealed class CorrelationIdEnricherTests
{
    private static readonly MessageTemplateParser TemplateParser = new();

    private static LogEvent BuildLogEvent() =>
        new(DateTimeOffset.UtcNow, LogEventLevel.Information, null, TemplateParser.Parse("message"), []);

    [Fact]
    public void Enrich_WithACorrelationIdPushed_AddsTheProperty()
    {
        var accessor = new AsyncLocalCorrelationIdAccessor();
        CorrelationId correlationId = CorrelationId.New();
        var sut = new CorrelationIdEnricher(accessor);
        LogEvent logEvent = BuildLogEvent();

        using (accessor.Push(correlationId))
        {
            sut.Enrich(logEvent, new TestPropertyFactory());
        }

        logEvent.Properties["CorrelationId"].Should().BeOfType<ScalarValue>()
            .Which.Value.Should().Be(correlationId.ToString());
    }

    [Fact]
    public void Enrich_WithNoCorrelationIdPushed_AddsNoProperty()
    {
        var accessor = new AsyncLocalCorrelationIdAccessor();
        var sut = new CorrelationIdEnricher(accessor);
        LogEvent logEvent = BuildLogEvent();

        sut.Enrich(logEvent, new TestPropertyFactory());

        logEvent.Properties.Should().NotContainKey("CorrelationId");
    }

    private sealed class TestPropertyFactory : Serilog.Core.ILogEventPropertyFactory
    {
        public LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false) =>
            new(name, new ScalarValue(value));
    }
}

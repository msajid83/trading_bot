using TradingBot.Infrastructure.Diagnostics.Logging;

namespace TradingBot.Infrastructure.Tests.Diagnostics.Logging;

public sealed class SensitiveDataRedactorTests
{
    [Theory]
    [InlineData("ApiKey")]
    [InlineData("apiKey")]
    [InlineData("ApiSecret")]
    [InlineData("Password")]
    [InlineData("password")]
    [InlineData("Credential")]
    [InlineData("PrivateKey")]
    [InlineData("Token")]
    [InlineData("AccessToken")]
    public void IsSensitiveName_MatchesKnownSecretShapedNames(string propertyName)
    {
        SensitiveDataRedactor.IsSensitiveName(propertyName).Should().BeTrue();
    }

    [Theory]
    [InlineData("BotState")]
    [InlineData("CorrelationId")]
    [InlineData("SequenceNumber")]
    [InlineData("EntryHash")]
    [InlineData("PreviousEntryHash")]
    public void IsSensitiveName_DoesNotFlagBenignNames(string propertyName)
    {
        SensitiveDataRedactor.IsSensitiveName(propertyName).Should().BeFalse();
    }
}

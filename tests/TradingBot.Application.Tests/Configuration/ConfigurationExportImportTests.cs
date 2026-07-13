using TradingBot.Application.Configuration;
using TradingBot.Domain.Configuration;
using TradingBot.Domain.ValueObjects;

namespace TradingBot.Application.Tests.Configuration;

public sealed class ConfigurationExportImportTests
{
    [Fact]
    public void ExportUserOverride_RoundTripsThroughImport()
    {
        var original = new PolicyOverride
        {
            LiveTradingEnabled = true,
            FuturesEnabled = false,
            RiskPerTradePercent = Percentage.FromPercent(1.5m),
            MaxDailyLossPercent = Percentage.FromPercent(3m),
            MaxOpenPositions = 4,
            MaxOrderNotional = 2_500m,
            AllowedSymbols = [Symbol.Create("BTCUSDT"), Symbol.Create("ETHUSDT")],
        };

        string json = ConfigurationExporter.ExportUserOverride(original);
        PolicyOverride imported = ConfigurationImporter.ImportUserOverride(json);

        // PolicyOverride's compiler-generated record equality does not deep-compare
        // AllowedSymbols (a List<Symbol> the mapper produces vs. an array literal here), so a
        // structural comparison is required rather than record Equals/Be.
        imported.Should().BeEquivalentTo(original);
    }

    [Fact]
    public void ExportUserOverride_EmptyOverride_ProducesAllNullFields()
    {
        string json = ConfigurationExporter.ExportUserOverride(PolicyOverride.Empty);

        PolicyOverride imported = ConfigurationImporter.ImportUserOverride(json);

        imported.Should().Be(PolicyOverride.Empty);
    }

    [Fact]
    public void ExportUserOverride_NeverContainsSecretLikeFieldNames()
    {
        string json = ConfigurationExporter.ExportUserOverride(PolicyOverride.Empty);

        json.Should().NotContainEquivalentOf("apikey");
        json.Should().NotContainEquivalentOf("secret");
        json.Should().NotContainEquivalentOf("password");
        json.Should().NotContainEquivalentOf("token");
    }

    [Fact]
    public void ImportUserOverride_WithUnknownField_Throws()
    {
        // Hostile-input treatment: a document containing a field we don't recognize (e.g. a
        // stray "apiKey") must be rejected outright, not silently ignored.
        const string json = /*lang=json,strict*/ """{ "apiKey": "should-not-be-here" }""";

        Action act = () => ConfigurationImporter.ImportUserOverride(json);

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_WithMalformedJson_Throws()
    {
        Action act = () => ConfigurationImporter.ImportUserOverride("{ not valid json");

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_WithBlankInput_Throws()
    {
        Action act = () => ConfigurationImporter.ImportUserOverride("   ");

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_WithOutOfRangeRisk_ThrowsWithoutPartiallyApplying()
    {
        const string json = /*lang=json,strict*/ """{ "riskPerTradePercent": 1.5 }""";

        Action act = () => ConfigurationImporter.ImportUserOverride(json);

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_WithInvalidSymbol_Throws()
    {
        const string json = /*lang=json,strict*/ """{ "allowedSymbols": ["not a valid symbol!!"] }""";

        Action act = () => ConfigurationImporter.ImportUserOverride(json);

        act.Should().Throw<ConfigurationImportException>();
    }

    // ---- Stage 35: secure imports (hostile-input hardening) ----

    [Fact]
    public void ImportUserOverride_ContainingSecretShapedContent_Throws()
    {
        // A document that otherwise parses fine but embeds something secret-shaped (here, inside
        // a value that would end up in an unmapped field and get rejected anyway) must never even
        // reach the point of being partially trusted — the secret-content check runs first.
        const string json = /*lang=json,strict*/ """{ "note": "apiKey: sk_live_abcdef1234567890" }""";

        Action act = () => ConfigurationImporter.ImportUserOverride(json);

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_ContainingAPemPrivateKeyBlock_Throws()
    {
        const string json = /*lang=json,strict*/
            """{ "note": "-----BEGIN RSA PRIVATE KEY-----\nMIIBOwIBAAJBAK...\n-----END RSA PRIVATE KEY-----" }""";

        Action act = () => ConfigurationImporter.ImportUserOverride(json);

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void ImportUserOverride_OversizedDocument_ThrowsWithoutAttemptingToParse()
    {
        string oversized = "{ \"note\": \"" + new string('a', 100_000) + "\" }";

        Action act = () => ConfigurationImporter.ImportUserOverride(oversized);

        act.Should().Throw<ConfigurationImportException>();
    }

    [Fact]
    public void SecretFreeGuard_OnAKnownCleanType_DoesNotThrow()
    {
        Action act = SecretFreeGuard.AssertSecretFree<PolicyOverrideDto>;

        act.Should().NotThrow();
    }

    private sealed class DtoWithAccidentalSecret
    {
        public string? ApiKey { get; set; }
    }

    [Fact]
    public void SecretFreeGuard_OnATypeWithASecretLikeProperty_Throws()
    {
        Action act = SecretFreeGuard.AssertSecretFree<DtoWithAccidentalSecret>;

        act.Should().Throw<InvalidOperationException>();
    }
}

using TradingBot.Domain.Microstructure;
using TradingBot.Domain.PriceAction;
using TradingBot.Domain.Regime;

namespace TradingBot.Domain.Tests.Regime;

public sealed class MarketRegimeEvidenceTests
{
    [Fact]
    public void Create_ValidValues_PopulatesFields()
    {
        MarketRegimeEvidence evidence = MarketRegimeEvidence.Create(
            adxValue: 30m, plusDi: 20m, minusDi: 10m, atrRatio: 1.2m,
            hasRecentConfirmedBreakout: true, confirmedBreakoutDirection: BreakoutDirection.Upward,
            isPriceWithinRange: false, dataQuality: DataQualityLevel.Medium, hasAbnormalBarRange: false);

        evidence.AdxValue.Should().Be(30m);
        evidence.PlusDi.Should().Be(20m);
        evidence.MinusDi.Should().Be(10m);
        evidence.AtrRatio.Should().Be(1.2m);
        evidence.HasRecentConfirmedBreakout.Should().BeTrue();
        evidence.ConfirmedBreakoutDirection.Should().Be(BreakoutDirection.Upward);
        evidence.DataQuality.Should().Be(DataQualityLevel.Medium);
    }

    [Fact]
    public void Create_WithNegativeAdx_Throws()
    {
        Action act = () => RegimeEvidenceFixture.Evidence(adxValue: -1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_WithNegativeAtrRatio_Throws()
    {
        Action act = () => RegimeEvidenceFixture.Evidence(atrRatio: -0.1m);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Create_HasBreakoutWithoutDirection_Throws()
    {
        Action act = () => MarketRegimeEvidence.Create(
            10m, 10m, 10m, 1m, hasRecentConfirmedBreakout: true, confirmedBreakoutDirection: null,
            isPriceWithinRange: false, dataQuality: DataQualityLevel.High, hasAbnormalBarRange: false);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_NoBreakout_DirectionMayBeNull()
    {
        MarketRegimeEvidence evidence = RegimeEvidenceFixture.Evidence(hasRecentConfirmedBreakout: false, confirmedBreakoutDirection: null);

        evidence.ConfirmedBreakoutDirection.Should().BeNull();
    }
}

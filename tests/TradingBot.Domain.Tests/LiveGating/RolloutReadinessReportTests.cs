using TradingBot.Domain.LiveGating;
using TradingBot.Domain.Validation;

namespace TradingBot.Domain.Tests.LiveGating;

public sealed class RolloutReadinessReportTests
{
    private static readonly PromotionGateResult Passing = new(true, []);
    private static readonly PromotionGateResult Failing = new(false, ["walk-forward failure"]);
    private static readonly SoakResult SoakPassing = new(true, []);
    private static readonly SoakResult SoakFailing = new(false, ["soak failure"]);
    private static readonly ShadowGateResult ShadowPassing = new(true, []);
    private static readonly ShadowGateResult ShadowFailing = new(false, ["shadow failure"]);

    [Fact]
    public void IsReady_AllFourGatesPass_IsTrue()
    {
        var report = new RolloutReadinessReport(Passing, SoakPassing, SoakPassing, ShadowPassing);

        report.IsReady.Should().BeTrue();
        report.AllReasons.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public void IsReady_AnySingleGateFails_IsFalse(bool wf, bool paper, bool testnet, bool shadow)
    {
        var report = new RolloutReadinessReport(
            wf ? Passing : Failing,
            paper ? SoakPassing : SoakFailing,
            testnet ? SoakPassing : SoakFailing,
            shadow ? ShadowPassing : ShadowFailing);

        report.IsReady.Should().BeFalse("all four gates are mandatory, not optional");
    }

    [Fact]
    public void AllReasons_AggregatesReasonsFromEveryFailingGate()
    {
        var report = new RolloutReadinessReport(Failing, SoakFailing, SoakFailing, ShadowFailing);

        report.AllReasons.Should().HaveCount(4);
        report.AllReasons.Should().Contain(["walk-forward failure", "soak failure", "shadow failure"]);
    }

    [Fact]
    public void IsReady_AllGatesFail_IsFalse()
    {
        var report = new RolloutReadinessReport(Failing, SoakFailing, SoakFailing, ShadowFailing);

        report.IsReady.Should().BeFalse();
    }
}

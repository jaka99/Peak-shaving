using PeakShaving.Core.Economics;
using PeakShaving.Core.Tests.PowerFlow;
using static PeakShaving.Core.Tests.Economics.EconomicsTestData;

namespace PeakShaving.Core.Tests.Economics;

/// <summary>
/// Testovi poređenja „bez i sa upravljanjem" (SimulationComparison) i pokretanja istog profila
/// za više granica (LimitSweep), na mreži bez gubitaka i četiri koraka iz ručnog primera obračuna.
/// </summary>
public class LimitSweepTests
{
    [Fact]
    public void Comparison_GivesSameSummaryAsManualCalculation()
    {
        // Isti ručni primer kao u SummaryCalculatorTests: neto ušteda 297 500 din.
        var comparison = SimulationComparison.Run(QuarterHourProfile(1000, 1400, 1400, 900), TestNetworks.TwoNode(0, 0), ExampleParameters());

        Assert.Equal(1400.0, comparison.WithoutControl.Steps.Max(s => s.GridPowerKw), precision: 9);
        Assert.Equal(1100.0, comparison.WithControl.Steps.Max(s => s.GridPowerKw), tolerance: 0.01);
        Assert.Equal(297_500.0, comparison.Summary.Savings.NetSavingsRsd, tolerance: 15);
    }

    [Fact]
    public void Sweep_RunsEveryLimitInGivenOrder()
    {
        // Granica 1100: isti ručni primer.
        // Granica 1200: potrebno 200 kW → baterija 100 + agregat 100, obračunska snaga 1200 kW.
        // Granica 1500: nema prekoračenja, ali pravilo sa pragom puni bateriju sve do granice:
        //               u koraku 2 je 1400 + 100 (punjenje) = 1500 kW. Obračunska snaga RASTE sa 1400
        //               na 1500 kW, pa je ušteda na snazi negativna: (1400 − 1500) · 1000 = −100 000 din.
        //               Previsoka granica je zato štetna — to pokazuje i scenario 5.
        var points = LimitSweep.Run(QuarterHourProfile(1000, 1400, 1400, 900), TestNetworks.TwoNode(0, 0), ExampleParameters(),
            [1100, 1200, 1500]);

        Assert.Equal([1100.0, 1200.0, 1500.0], points.Select(p => p.GridLimitKw));

        Assert.Equal(1100.0, points[0].Summary.WithControl.BillingDemandKw, tolerance: 0.01);
        Assert.Equal(1200.0, points[1].Summary.WithControl.BillingDemandKw, tolerance: 0.01);
        Assert.Equal(1500.0, points[2].Summary.WithControl.BillingDemandKw, tolerance: 0.01);

        Assert.Equal(300_000.0, points[0].Summary.Savings.DemandCostSavingsRsd, tolerance: 10);
        Assert.Equal(200_000.0, points[1].Summary.Savings.DemandCostSavingsRsd, tolerance: 10);
        Assert.Equal(-100_000.0, points[2].Summary.Savings.DemandCostSavingsRsd, tolerance: 10);
        Assert.Equal(0, points[2].Summary.WithoutControl.ExceedanceCount);
    }

    [Fact]
    public void Sweep_WithoutLimits_IsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            LimitSweep.Run(QuarterHourProfile(1000, 1400), TestNetworks.TwoNode(0, 0), ExampleParameters(), []));
    }
}

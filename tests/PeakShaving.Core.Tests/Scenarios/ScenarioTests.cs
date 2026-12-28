using PeakShaving.Core.Economics;
using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;

namespace PeakShaving.Core.Tests.Scenarios;

/// <summary>
/// Pet scenarija iz specifikacije, učitanih iz data/scenarios/. Svaki test
/// proverava ponašanje zbog koga je scenario napravljen. Brojevi u fajlovima su izabrani
/// tako da se svako ponašanje jasno vidi.
/// </summary>
public class ScenarioTests
{
    private const double Tolerance = PeakShavingController.PowerToleranceKw;

    private static (Scenario Scenario, ComparisonResult Result) Run(string fileName)
    {
        var scenario = DataFiles.Scenario(fileName);
        return (scenario, SimulationComparison.Run(scenario.Profile, scenario.Network, scenario.Parameters));
    }

    [Fact]
    public void Scenario1_TypicalDay_BatteryAloneCoversModeratePeak()
    {
        var (scenario, result) = Run("1-typical-day.json");
        var summary = result.Summary;
        double limitKw = scenario.Parameters.GridLimitKw;

        Assert.Equal(96, scenario.Profile.Samples.Count);                 // jedan dan sa korakom 15 min
        Assert.Equal(1, summary.WithoutControl.ExceedanceCount);          // jedan umeren vrh
        Assert.True(summary.WithoutControl.BillingDemandKw > limitKw);
        Assert.True(summary.Exceedances.Single().IsCovered);
        Assert.Equal(0, summary.WithControl.UncoveredExceedanceCount);
        Assert.True(summary.WithControl.BillingDemandKw <= limitKw + Tolerance);
        Assert.Equal(0.0, summary.WithControl.GeneratorEnergyKwh);        // agregat nije bio potreban
        Assert.True(summary.Savings.NetSavingsRsd > 0);
    }

    [Fact]
    public void Scenario2_LongPeak_BatteryReachesMinimumAndGeneratorTakesOver()
    {
        var (scenario, result) = Run("2-long-peak.json");
        var summary = result.Summary;
        var battery = scenario.Parameters.Battery;

        Assert.Equal(0, summary.WithControl.UncoveredExceedanceCount);
        Assert.True(summary.WithControl.BillingDemandKw <= scenario.Parameters.GridLimitKw + Tolerance);

        // Baterija se isprazni do E_min, a agregat radi.
        Assert.Equal(battery.MinEnergyKwh, result.WithControl.Steps.Min(s => s.BatteryEnergyKwh), precision: 6);
        Assert.True(summary.WithControl.GeneratorEnergyKwh > 0);

        // Na kraju vrha agregat radi punom snagom, jer baterija više ne može.
        var stepsAtMinimum = result.WithControl.Steps.Where(s => s.BatteryEnergyKwh <= battery.MinEnergyKwh + 1e-6 && s.DischargePowerKw == 0);
        Assert.Contains(stepsAtMinimum, s => s.GeneratorPowerKw > 0);
    }

    [Fact]
    public void Scenario3_InsufficientBattery_LeavesPeakUncovered()
    {
        var (scenario, result) = Run("3-insufficient-battery.json");
        var summary = result.Summary;
        var longPeak = DataFiles.Scenario("2-long-peak.json");

        // Isti profil kao scenario 2, samo manja baterija i agregat.
        Assert.Equal(longPeak.Profile.Samples, scenario.Profile.Samples);

        Assert.True(summary.WithControl.UncoveredExceedanceCount >= 1);
        Assert.False(summary.Exceedances.Single().IsCovered);
        Assert.True(summary.WithControl.BillingDemandKw > scenario.Parameters.GridLimitKw + Tolerance);

        // Upravljanje i dalje smanjuje obračunsku snagu, samo ne do granice.
        Assert.True(summary.WithControl.BillingDemandKw < summary.WithoutControl.BillingDemandKw);
    }

    [Fact]
    public void Scenario4_MonthWithTwoClosePeaks_ExactlyOneUncoveredExceedance()
    {
        var (scenario, result) = Run("4-month-close-peaks.json");
        var summary = result.Summary;

        Assert.Equal(2880, scenario.Profile.Samples.Count);               // 30 dana sa korakom 15 min
        Assert.NotNull(scenario.Parameters.Prices.HourlyEnergyPricesRsdPerKwh);   // mesec se obračunava po tarifi

        // Tačno jedno nepokriveno prekoračenje, i to drugi od dva bliska vrha.
        var uncovered = Assert.Single(summary.Exceedances, e => !e.IsCovered);
        int index = summary.Exceedances.ToList().IndexOf(uncovered);
        Assert.True(index > 0);
        var previous = summary.Exceedances[index - 1];
        Assert.True(previous.IsCovered);
        Assert.Equal(uncovered.Start.Date, previous.Start.Date);          // isti dan

        // Baterija se između dva vrha ne napuni: na početku prvog je puna (E_max), na početku drugog nije,
        // pa se u drugom vrhu isprazni do E_min i ostatak ne može da se pokrije.
        var battery = scenario.Parameters.Battery;
        Assert.Equal(battery.MaxEnergyKwh, previous.BatteryEnergyAtStartKwh, precision: 6);
        Assert.True(uncovered.BatteryEnergyAtStartKwh < battery.MaxEnergyKwh - 100);
        var secondPeakSteps = result.WithControl.Steps
            .Where(s => s.Timestamp >= uncovered.Start && s.Timestamp < uncovered.Start.AddHours(uncovered.DurationHours));
        Assert.Contains(secondPeakSteps, s => s.BatteryEnergyKwh <= battery.MinEnergyKwh + 1e-6);

        Assert.Equal(1, summary.WithControl.UncoveredExceedanceCount);
        Assert.True(summary.WithControl.BillingDemandKw > scenario.Parameters.GridLimitKw + Tolerance);
        Assert.True(summary.WithControl.BillingDemandKw < summary.WithoutControl.BillingDemandKw);
    }

    [Fact]
    public void Scenario5_SameProfileForSeveralLimits()
    {
        var scenario = DataFiles.Scenario("5-limit-sweep.json");
        var month = DataFiles.Scenario("4-month-close-peaks.json");
        Assert.NotNull(scenario.GridLimitsKw);
        Assert.Equal(month.Profile.Samples, scenario.Profile.Samples);   // isti mesečni profil kao scenario 4

        var points = LimitSweep.Run(scenario.Profile, scenario.Network, scenario.Parameters, scenario.GridLimitsKw);
        Assert.Equal(scenario.GridLimitsKw, points.Select(p => p.GridLimitKw));

        // Granice su u fajlu poređane od najmanje ka najvećoj.
        for (int i = 1; i < points.Count; i++)
        {
            var lower = points[i - 1].Summary;
            var higher = points[i].Summary;

            // Viša granica → manje (ili isto) prekoračenja i nepokrivenih prekoračenja.
            Assert.True(higher.WithoutControl.ExceedanceCount <= lower.WithoutControl.ExceedanceCount);
            Assert.True(higher.WithControl.UncoveredExceedanceCount <= lower.WithControl.UncoveredExceedanceCount);
        }

        // Najniža granica je preniska: baterija i agregat ne mogu da je drže.
        Assert.True(points[0].Summary.WithControl.UncoveredExceedanceCount > 0);

        // Najviša granica je iznad svih vrhova: nema prekoračenja, pa upravljanje ne smanjuje
        // obračunsku snagu — ušteda na snazi nije pozitivna (punjenje do granice može je čak i povećati).
        var highest = points[^1].Summary;
        Assert.Equal(0, highest.WithoutControl.ExceedanceCount);
        Assert.True(highest.Savings.DemandCostSavingsRsd <= 1.0);

        // Bar jedna granica između daje 0 nepokrivenih i pozitivnu neto uštedu.
        Assert.Contains(points, p => p.Summary.WithControl.UncoveredExceedanceCount == 0 && p.Summary.Savings.NetSavingsRsd > 0);
    }
}

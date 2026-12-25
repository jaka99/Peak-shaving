using PeakShaving.Core.Economics;
using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;
using PeakShaving.Core.Tests.PowerFlow;
using static PeakShaving.Core.Tests.Economics.EconomicsTestData;

namespace PeakShaving.Core.Tests.Economics;

/// <summary>
/// Testovi pokazatelja i neto uštede. Prvi test je ručni primer iz faze 4 u PLAN.md (isti 4 koraka
/// iz faze 3); ostali proveravaju brojanje prekoračenja, stanje baterije na njihovom početku i tarifu.
/// Svi koriste mrežu bez gubitaka, da bi sve vrednosti mogle da se izračunaju ručno.
/// </summary>
public class SummaryCalculatorTests
{
    private static SimulationSummary Summarize(LoadProfile profile, SimulationParameters parameters)
    {
        var network = TestNetworks.TwoNode(0, 0);
        return SummaryCalculator.Create(
            withoutControl: Simulator.RunWithoutControl(profile, network, parameters),
            withControl: Simulator.Run(profile, network, parameters));
    }

    [Fact]
    public void FourSteps_FromPlan_GiveNetSavingsOf297500()
    {
        // PLAN.md, faza 4, test 1:
        // obračunska snaga:   bez 1400 kW, sa 1100 kW
        // energija iz mreže:  bez (1000 + 1400 + 1400 + 900) · 0,25 = 1175 kWh
        //                     sa  (1100 + 1100 + 1100 + 1000) · 0,25 = 1075 kWh
        // energija agregata:  (200 + 200) · 0,25 = 100 kWh
        // neto ušteda = (1400 − 1100) · 1000 + (1175 − 1075) · 15 − 100 · 40 = 300 000 + 1500 − 4000 = 297 500 din
        var summary = Summarize(QuarterHourProfile(1000, 1400, 1400, 900), PlanParameters());

        Assert.Equal(1400.0, summary.WithoutControl.BillingDemandKw, precision: 9);
        Assert.Equal(1100.0, summary.WithControl.BillingDemandKw, tolerance: 0.01);
        Assert.Equal(1175.0, summary.WithoutControl.GridEnergyKwh, precision: 9);
        Assert.Equal(1075.0, summary.WithControl.GridEnergyKwh, tolerance: 0.01);
        Assert.Equal(100.0, summary.WithControl.GeneratorEnergyKwh, tolerance: 0.01);
        Assert.Equal(0.0, summary.WithoutControl.GeneratorEnergyKwh);

        Assert.Equal(300_000.0, summary.Savings.DemandCostSavingsRsd, tolerance: 10);
        Assert.Equal(1_500.0, summary.Savings.EnergyCostSavingsRsd, tolerance: 1);
        Assert.Equal(4_000.0, summary.Savings.GeneratorCostRsd, tolerance: 1);
        Assert.Equal(297_500.0, summary.Savings.NetSavingsRsd, tolerance: 15);
    }

    [Fact]
    public void FourSteps_BatteryEnergyBalance()
    {
        // Baterija se puni u koracima 1 i 4 (2 · 100 kW · 0,25 h = 50 kWh iz mreže)
        // i prazni u koracima 2 i 3 (2 · 100 kW · 0,25 h = 50 kWh u mrežu).
        // Gubici u bateriji: 50 · (1 − 0,95) + 50 · (1/0,95 − 1) = 2,5 + 2,6316 = 5,1316 kWh,
        // što je tačno pad energije: 120 − 114,8684 = 5,1316 kWh.
        var summary = Summarize(QuarterHourProfile(1000, 1400, 1400, 900), PlanParameters());

        Assert.Equal(50.0, summary.WithControl.BatteryChargedEnergyKwh, tolerance: 0.01);
        Assert.Equal(50.0, summary.WithControl.BatteryDischargedEnergyKwh, tolerance: 0.01);
        Assert.Equal(5.1316, summary.WithControl.BatteryLossKwh, tolerance: 0.001);
        Assert.Equal(0.0, summary.WithControl.LineLossKwh);   // mreža bez gubitaka
    }

    [Fact]
    public void FourSteps_ExceedanceCountsAndDuration()
    {
        // Koraci 2 i 3 (1400 kW) su jedno prekoračenje od 2 · 15 min = 0,5 h.
        var summary = Summarize(QuarterHourProfile(1000, 1400, 1400, 900), PlanParameters());

        Assert.Equal(1, summary.WithoutControl.ExceedanceCount);
        Assert.Equal(0.5, summary.WithoutControl.ExceedanceDurationHours, precision: 12);
        Assert.Equal(1, summary.WithoutControl.UncoveredExceedanceCount);   // bez upravljanja ništa nije pokriveno

        Assert.Equal(0, summary.WithControl.ExceedanceCount);
        Assert.Equal(0.0, summary.WithControl.ExceedanceDurationHours);
        Assert.Equal(0, summary.WithControl.UncoveredExceedanceCount);
        Assert.Equal(1, summary.WithControl.GeneratorStartCount);
    }

    [Fact]
    public void TwoExceedances_BatteryAvailabilityAtStartOfEach()
    {
        // Opterećenja: 1000, 1400, 1000, 1300, 1300 kW → dva prekoračenja: korak 2 i koraci 4–5.
        // E: korak 1 punjenje 100 kW → 143,75
        //    korak 2 pražnjenje 100 kW (+ agregat 200) → 143,75 − 26,3158 = 117,4342
        //    korak 3 punjenje 100 kW → 117,4342 + 23,75 = 141,1842
        //    koraci 4 i 5: pražnjenje 100 kW + agregat 100 kW
        // Stanje na početku: 1. prekoračenje 143,75 kWh (71,875 %), 2. prekoračenje 141,1842 kWh (70,592 %).
        var summary = Summarize(QuarterHourProfile(1000, 1400, 1000, 1300, 1300), PlanParameters());

        Assert.Equal(2, summary.Exceedances.Count);

        var first = summary.Exceedances[0];
        Assert.Equal(Start.AddMinutes(15), first.Start);
        Assert.Equal(1, first.StepCount);
        Assert.Equal(0.25, first.DurationHours, precision: 12);
        Assert.Equal(300.0, first.MaxExcessKw, precision: 9);
        Assert.Equal(143.75, first.BatteryEnergyAtStartKwh, precision: 9);
        Assert.Equal(71.875, first.BatteryStateOfChargeAtStartPercent, precision: 9);
        Assert.True(first.IsCovered);

        var second = summary.Exceedances[1];
        Assert.Equal(Start.AddMinutes(45), second.Start);
        Assert.Equal(2, second.StepCount);
        Assert.Equal(141.1842, second.BatteryEnergyAtStartKwh, tolerance: 0.0001);
        Assert.True(second.IsCovered);

        Assert.Equal(2, summary.WithoutControl.ExceedanceCount);
        Assert.Equal(0.75, summary.WithoutControl.ExceedanceDurationHours, precision: 12);
        Assert.Equal(2, summary.WithControl.GeneratorStartCount);   // agregat se uključuje dva puta
    }

    [Fact]
    public void FirstStepExceedance_UsesInitialBatteryEnergy()
    {
        var summary = Summarize(QuarterHourProfile(1400, 1000), PlanParameters());

        Assert.Equal(120.0, summary.Exceedances[0].BatteryEnergyAtStartKwh);
    }

    [Fact]
    public void UncoveredExceedance_IsCountedInBothColumns()
    {
        // 1500 kW: baterija 100 + agregat 250 = 350 kW < potrebnih 400 kW → nepokriveno 50 kW.
        var summary = Summarize(QuarterHourProfile(1000, 1500, 1000), PlanParameters());

        Assert.False(summary.Exceedances[0].IsCovered);
        Assert.Equal(1, summary.WithoutControl.UncoveredExceedanceCount);
        Assert.Equal(1, summary.WithControl.ExceedanceCount);
        Assert.Equal(1, summary.WithControl.UncoveredExceedanceCount);
        Assert.Equal(1150.0, summary.WithControl.BillingDemandKw, tolerance: 0.01);
    }

    [Fact]
    public void Tariff_EnergyPriceIsTakenForHourOfEachStep()
    {
        // PLAN.md, faza 4, test 3. Tarifa: 8 din/kWh do 7 h, 18 din/kWh od 7 h.
        // Bez upravljanja, 4 koraka po 1000 kW: 06:30 i 06:45 po noćnoj, 07:00 i 07:15 po dnevnoj ceni.
        // Trošak = 1000 · 0,25 · 8 · 2 + 1000 · 0,25 · 18 · 2 = 4000 + 9000 = 13 000 din
        // (sa jedinstvenom cenom 15 din/kWh bilo bi 1000 · 4 · 0,25 · 15 = 15 000 din).
        double[] tariff = Enumerable.Range(0, 24).Select(hour => hour < 7 ? 8.0 : 18.0).ToArray();
        var profile = Profile(Start.AddHours(6.5), 15, 1000, 1000, 1000, 1000);

        var withTariff = Summarize(profile, PlanParameters(tariff));
        var withoutTariff = Summarize(profile, PlanParameters());

        Assert.Equal(13_000.0, withTariff.WithoutControl.EnergyCostRsd, precision: 6);
        Assert.Equal(15_000.0, withoutTariff.WithoutControl.EnergyCostRsd, precision: 6);
    }

    [Fact]
    public void RunWithoutControl_BatteryAndGeneratorDoNothing()
    {
        var result = Simulator.RunWithoutControl(QuarterHourProfile(1000, 1400), TestNetworks.TwoNode(0, 0), PlanParameters());

        Assert.All(result.Steps, step =>
        {
            Assert.Equal(0.0, step.DischargePowerKw);
            Assert.Equal(0.0, step.ChargePowerKw);
            Assert.Equal(0.0, step.GeneratorPowerKw);
            Assert.Equal(120.0, step.BatteryEnergyKwh);
            Assert.Equal(step.GridPowerWithoutControlKw, step.GridPowerKw);
        });
    }
}

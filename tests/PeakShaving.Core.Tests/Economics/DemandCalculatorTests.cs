using PeakShaving.Core.Economics;
using PeakShaving.Core.Simulation;
using PeakShaving.Core.Tests.PowerFlow;
using static PeakShaving.Core.Tests.Economics.EconomicsTestData;

namespace PeakShaving.Core.Tests.Economics;

/// <summary>
/// Testovi petnaestominutnih proseka i obračunske snage. Koristi se simulacija bez upravljanja
/// na mreži bez gubitaka, pa je snaga iz mreže tačno jednaka opterećenju i lako se računa ručno.
/// </summary>
public class DemandCalculatorTests
{
    [Fact]
    public void OneMinuteResolution_BillingDemandIsHighestAverage_NotHighestSample()
    {
        // Ručni primer: dva intervala po 15 uzoraka od 1 min:
        // 00:00–00:15: 14 × 1000 kW i jedan uzorak 1300 kW → prosek (14 · 1000 + 1300) / 15 = 15 300 / 15 = 1020 kW
        // 00:15–00:30: 15 × 1010 kW                        → prosek 1010 kW
        // Obračunska snaga = 1020 kW, a ne najveći uzorak 1300 kW.
        double[] loads = [.. Enumerable.Repeat(1000.0, 7), 1300.0, .. Enumerable.Repeat(1000.0, 7), .. Enumerable.Repeat(1010.0, 15)];
        var result = Simulator.RunWithoutControl(Profile(Start, 1, loads), TestNetworks.TwoNode(0, 0), ExampleParameters());

        var intervals = DemandCalculator.ComputeIntervalAverages(result);

        Assert.Equal(2, intervals.Count);
        Assert.Equal(Start, intervals[0].Start);
        Assert.Equal(15, intervals[0].SampleCount);
        Assert.Equal(1020.0, intervals[0].AveragePowerKw, precision: 9);
        Assert.Equal(1010.0, intervals[1].AveragePowerKw, precision: 9);
        Assert.Equal(1020.0, DemandCalculator.GetBillingDemandKw(result), precision: 9);
    }

    [Fact]
    public void QuarterHourResolution_EachSampleIsItsOwnInterval()
    {
        var result = Simulator.RunWithoutControl(QuarterHourProfile(1000, 1400, 1400, 900), TestNetworks.TwoNode(0, 0), ExampleParameters());

        var intervals = DemandCalculator.ComputeIntervalAverages(result);

        Assert.Equal([1000.0, 1400.0, 1400.0, 900.0], intervals.Select(i => i.AveragePowerKw));
        Assert.Equal(1400.0, DemandCalculator.GetBillingDemandKw(result));
    }

    [Fact]
    public void IntervalsAreAlignedToClock_PartialIntervalsUseAvailableSamples()
    {
        // Profil sa korakom 5 min počinje u 00:10: prvi interval (00:00–00:15) ima samo jedan uzorak.
        // 00:10 → 1200 kW                   → interval 00:00, prosek 1200 kW (1 uzorak)
        // 00:15, 00:20, 00:25 → 900, 1000, 1100 → interval 00:15, prosek 1000 kW (3 uzorka)
        var result = Simulator.RunWithoutControl(
            Profile(Start.AddMinutes(10), 5, 1200, 900, 1000, 1100), TestNetworks.TwoNode(0, 0), ExampleParameters());

        var intervals = DemandCalculator.ComputeIntervalAverages(result);

        Assert.Equal([Start, Start.AddMinutes(15)], intervals.Select(i => i.Start));
        Assert.Equal([1, 3], intervals.Select(i => i.SampleCount));
        Assert.Equal(1200.0, intervals[0].AveragePowerKw, precision: 9);
        Assert.Equal(1000.0, intervals[1].AveragePowerKw, precision: 9);
    }

    [Fact]
    public void SamplesCrossingIntervalBoundary_AreRejected()
    {
        // Korak 15 min od 00:10: uzorak 00:10–00:25 prelazi granicu 00:15 i ne pripada ni jednom intervalu ceo.
        var result = Simulator.RunWithoutControl(
            Profile(Start.AddMinutes(10), 15, 1000, 1000), TestNetworks.TwoNode(0, 0), ExampleParameters());

        Assert.Throws<ArgumentException>(() => DemandCalculator.ComputeIntervalAverages(result));
    }
}

using PeakShaving.Core.Models;
using PeakShaving.Core.Profiles;

namespace PeakShaving.Core.Tests.Profiles;

/// <summary>
/// Testovi generatora profila. Delovi profila (dnevni ciklus, vikend, vrh) proveravaju se
/// pojedinačno, sa isključenim šumom, da bi očekivane vrednosti mogle da se izračunaju ručno.
/// </summary>
public class LoadProfileGeneratorTests
{
    // 2. 3. 2026. je ponedeljak.
    private static readonly DateTime Monday = new(2026, 3, 2);

    private static ProfileGeneratorSettings Settings(int days = 1) => new()
    {
        Start = Monday,
        Days = days,
        BaseLoadKw = 1000,
    };

    private static double LoadAt(LoadProfile profile, DateTime time) =>
        profile.Samples.Single(s => s.Timestamp == time).LoadKw;

    [Fact]
    public void Month_With15MinuteStep_Has2880Samples()
    {
        // 30 dana · 24 h · 4 koraka na sat = 2880
        var profile = LoadProfileGenerator.Generate(Settings(days: 30));

        Assert.Equal(2880, profile.Samples.Count);
        Assert.Equal(0.25, profile.TimeStepHours);
        Assert.Equal(Monday, profile.Samples[0].Timestamp);
        Assert.Equal(Monday.AddDays(30).AddMinutes(-15), profile.Samples[^1].Timestamp);
    }

    [Fact]
    public void BaseLoadOnly_IsConstant()
    {
        var profile = LoadProfileGenerator.Generate(Settings());

        Assert.All(profile.Samples, s => Assert.Equal(1000.0, s.LoadKw));
    }

    [Fact]
    public void DailyCycle_HasMaximumAtPeakHourAndMinimumTwelveHoursLater()
    {
        // P = 1000 · (1 + 0,06 · cos(2π · (h − 15) / 24))
        // 15 h: cos 0 = 1 → 1060 kW;  3 h: cos(−π) = −1 → 940 kW;  9 h: cos(−π/2) = 0 → 1000 kW
        var profile = LoadProfileGenerator.Generate(Settings() with { DailyAmplitude = 0.06, DailyPeakHour = 15 });

        Assert.Equal(1060.0, LoadAt(profile, Monday.AddHours(15)), precision: 9);
        Assert.Equal(940.0, LoadAt(profile, Monday.AddHours(3)), precision: 9);
        Assert.Equal(1000.0, LoadAt(profile, Monday.AddHours(9)), precision: 9);
        Assert.Equal(1060.0, profile.Samples.Max(s => s.LoadKw), precision: 9);
    }

    [Fact]
    public void Weekend_ReducesLoad()
    {
        // Ponedeljak–petak 1000 kW, subota i nedelja 1000 · (1 − 0,05) = 950 kW.
        var profile = LoadProfileGenerator.Generate(Settings(days: 7) with { WeekendReduction = 0.05 });

        Assert.Equal(1000.0, LoadAt(profile, Monday.AddDays(4).AddHours(23.75)), precision: 9);  // petak 23:45
        Assert.Equal(950.0, LoadAt(profile, Monday.AddDays(5)), precision: 9);                    // subota 00:00
        Assert.Equal(950.0, LoadAt(profile, Monday.AddDays(6).AddHours(12)), precision: 9);       // nedelja
    }

    [Fact]
    public void Peak_AddsPowerOnlyDuringItsInterval()
    {
        // Vrh +300 kW od 13:00 u trajanju 1,5 h: koraci 13:00, 13:15, … 14:15 (6 koraka); 14:30 više nije.
        var peak = new LoadPeak { Start = Monday.AddHours(13), DurationHours = 1.5, ExtraPowerKw = 300 };
        var profile = LoadProfileGenerator.Generate(Settings() with { Peaks = [peak] });

        Assert.Equal(1000.0, LoadAt(profile, Monday.AddHours(12.75)));
        Assert.Equal(1300.0, LoadAt(profile, Monday.AddHours(13)));
        Assert.Equal(1300.0, LoadAt(profile, Monday.AddHours(14.25)));
        Assert.Equal(1000.0, LoadAt(profile, Monday.AddHours(14.5)));
        Assert.Equal(6, profile.Samples.Count(s => s.LoadKw == 1300.0));
    }

    [Fact]
    public void Noise_SameSeedGivesSameProfile_DifferentSeedDifferent()
    {
        var settings = Settings(days: 2) with { NoiseStdDev = 0.01, Seed = 42 };

        var first = LoadProfileGenerator.Generate(settings).Samples.Select(s => s.LoadKw).ToList();
        var second = LoadProfileGenerator.Generate(settings).Samples.Select(s => s.LoadKw).ToList();
        var otherSeed = LoadProfileGenerator.Generate(settings with { Seed = 43 }).Samples.Select(s => s.LoadKw).ToList();

        Assert.Equal(first, second);
        Assert.NotEqual(first, otherSeed);
    }

    [Fact]
    public void Noise_HasExpectedSpread()
    {
        // Šum sa σ = 1 %: srednja vrednost ≈ 1000 kW, standardna devijacija ≈ 10 kW.
        // Na 2880 uzoraka greška procene je mala, pa su dozvoljena odstupanja ±2 kW i ±1 kW.
        var loads = LoadProfileGenerator.Generate(Settings(days: 30) with { NoiseStdDev = 0.01, Seed = 7 })
            .Samples.Select(s => s.LoadKw).ToList();

        double mean = loads.Average();
        double stdDev = Math.Sqrt(loads.Sum(p => (p - mean) * (p - mean)) / loads.Count);

        Assert.Equal(1000.0, mean, tolerance: 2.0);
        Assert.Equal(10.0, stdDev, tolerance: 1.0);
    }

    [Fact]
    public void Loads_AreRoundedToOneWatt()
    {
        var profile = LoadProfileGenerator.Generate(Settings(days: 2) with { NoiseStdDev = 0.01, Seed = 1 });

        Assert.All(profile.Samples, s => Assert.Equal(Math.Round(s.LoadKw, 3), s.LoadKw));
    }

    [Theory]
    [InlineData(0, 15, 1000)]     // nijedan dan
    [InlineData(1, 7, 1000)]      // korak 7 min ne staje ceo broj puta u 15 min
    [InlineData(1, 15, -1)]       // negativno osnovno opterećenje
    public void InvalidSettings_AreRejected(int days, int stepMinutes, double baseLoadKw)
    {
        var settings = Settings(days) with { StepMinutes = stepMinutes, BaseLoadKw = baseLoadKw };

        Assert.Throws<ArgumentException>(() => LoadProfileGenerator.Generate(settings));
    }

    [Fact]
    public void NegativeNoise_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => LoadProfileGenerator.Generate(Settings() with { NoiseStdDev = -0.01 }));
    }
}

namespace PeakShaving.Core.Profiles;

/// <summary>
/// Podešavanja generatora profila: period, korak, osnovno opterećenje, dnevni i nedeljni ciklus,
/// šum (sa fiksnim seed-om) i ubačeni vrhovi. Ista podešavanja uvek daju isti profil.
/// Koristi ih LoadProfileGenerator; vrednosti za scenarije su u tools/PeakShaving.DataGenerator.
/// </summary>
public sealed record ProfileGeneratorSettings
{
    /// <summary>Trenutak prvog uzorka.</summary>
    public required DateTime Start { get; init; }

    /// <summary>Broj dana u profilu.</summary>
    public required int Days { get; init; }

    /// <summary>Korak profila [min]; 15 min mora biti njegov celobrojni umnožak.</summary>
    public int StepMinutes { get; init; } = 15;

    /// <summary>Osnovno opterećenje P_osnovno [kW] — srednja snaga radnim danom, bez vrhova.</summary>
    public required double BaseLoadKw { get; init; }

    /// <summary>Amplituda dnevnog ciklusa A_dan, kao udeo osnovnog opterećenja (0,06 = ±6 %).</summary>
    public double DailyAmplitude { get; init; }

    /// <summary>Sat u danu kada je dnevni ciklus najveći (npr. 15 = 15:00).</summary>
    public double DailyPeakHour { get; init; } = 15;

    /// <summary>Smanjenje opterećenja subotom i nedeljom, kao udeo osnovnog (0,05 = −5 %).</summary>
    public double WeekendReduction { get; init; }

    /// <summary>Standardna devijacija šuma σ, kao udeo trenutnog opterećenja (0,01 = 1 %).</summary>
    public double NoiseStdDev { get; init; }

    /// <summary>Seed generatora slučajnih brojeva; isti seed daje isti šum.</summary>
    public int Seed { get; init; }

    public IReadOnlyList<LoadPeak> Peaks { get; init; } = [];

    /// <exception cref="ArgumentException">Neko podešavanje nije ispravno.</exception>
    public void Validate()
    {
        if (Days <= 0)
            throw new ArgumentException("Profil mora imati bar jedan dan.");
        if (StepMinutes <= 0 || 15 % StepMinutes != 0)
            throw new ArgumentException("Korak profila mora biti 1, 3, 5 ili 15 min (15 min mora biti njegov celobrojni umnožak).");
        if (!(BaseLoadKw >= 0))
            throw new ArgumentException("Osnovno opterećenje ne sme biti negativno.");
        if (!(DailyAmplitude >= 0 && DailyAmplitude < 1))
            throw new ArgumentException("Amplituda dnevnog ciklusa mora biti u opsegu [0, 1).");
        if (!(WeekendReduction >= 0 && WeekendReduction < 1))
            throw new ArgumentException("Smanjenje vikendom mora biti u opsegu [0, 1).");
        if (!(NoiseStdDev >= 0))
            throw new ArgumentException("Standardna devijacija šuma ne sme biti negativna.");
        if (Peaks.Any(p => !(p.DurationHours > 0) || !double.IsFinite(p.ExtraPowerKw)))
            throw new ArgumentException("Svaki vrh mora imati trajanje veće od 0 i konačnu snagu.");
    }
}

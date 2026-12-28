using PeakShaving.Core.Models;

namespace PeakShaving.Core.Economics;

/// <summary>
/// Računa petnaestominutne proseke snage preuzete iz mreže i obračunsku snagu (najveći prosek),
/// kao što to radi brojilo. Intervali su poravnati sa satom (:00, :15, :30, :45).
/// Koriste ga SavingsCalculator i SummaryCalculator, a prozor ga koristi za grafik proseka.
/// </summary>
public static class DemandCalculator
{
    private static readonly TimeSpan DemandInterval = TimeSpan.FromMinutes(15);

    /// <exception cref="ArgumentException">Neki uzorak prelazi granicu petnaestominutnog intervala.</exception>
    public static IReadOnlyList<DemandInterval> ComputeIntervalAverages(SimulationResult result)
    {
        var steps = result.Steps;

        // Korak se uzima iz vremena (a ne iz TimeStepHours), da bi poređenje bilo tačno, bez zaokruživanja.
        // LoadProfile garantuje bar dva uzorka i stalan korak.
        TimeSpan step = steps[1].Timestamp - steps[0].Timestamp;

        var intervals = new List<DemandInterval>();
        DateTime? currentStart = null;
        double sumKw = 0;
        int count = 0;

        foreach (var s in steps)
        {
            // Pomak uzorka od početka njegovog intervala, npr. 10:20 → 5 min od 10:15.
            long offsetTicks = s.Timestamp.Ticks % DemandInterval.Ticks;

            // Uzorak traje ceo korak; ako ne počinje na celom broju koraka od početka intervala,
            // deo njega bi pao u sledeći interval (npr. korak 15 min od 10:10). Takav profil se odbija.
            if (offsetTicks % step.Ticks != 0)
                throw new ArgumentException(
                    $"Uzorak u {s.Timestamp:s} prelazi granicu petnaestominutnog intervala; " +
                    "profil mora da počne na celom broju koraka od :00, :15, :30 ili :45.");

            var intervalStart = new DateTime(s.Timestamp.Ticks - offsetTicks);
            if (intervalStart != currentStart)
            {
                if (currentStart is { } previous)
                    intervals.Add(CreateInterval(previous, sumKw, count));
                currentStart = intervalStart;
                sumKw = 0;
                count = 0;
            }

            sumKw += s.GridPowerKw;
            count++;
        }
        intervals.Add(CreateInterval(currentStart!.Value, sumKw, count));

        return intervals;
    }

    /// <summary>Obračunska snaga [kW] = najveći petnaestominutni prosek snage iz mreže.</summary>
    public static double GetBillingDemandKw(SimulationResult result) =>
        ComputeIntervalAverages(result).Max(interval => interval.AveragePowerKw);

    // Srednja snaga u intervalu: P_sr = Σ P_k / n   [kW]
    // Svi uzorci traju isto (stalan korak), pa je prosek po vremenu isto što i običan prosek.
    // Na početku ili kraju profila interval može imati manje uzoraka; tada je to prosek onih koji postoje.
    private static DemandInterval CreateInterval(DateTime start, double sumKw, int count) => new()
    {
        Start = start,
        AveragePowerKw = sumKw / count,
        SampleCount = count,
    };
}

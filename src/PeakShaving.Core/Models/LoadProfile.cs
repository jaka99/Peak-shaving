namespace PeakShaving.Core.Models;

/// <summary>
/// Vremenska serija ukupnog opterećenja data centra sa stalnim korakom.
/// Pri pravljenju proverava da je korak stalan i da se u 15 minuta uklapa ceo broj koraka,
/// jer se iz njega računaju petnaestominutni proseci. Pravi ga CsvProfileReader, a koristi simulator.
/// </summary>
public sealed class LoadProfile
{
    private static readonly TimeSpan DemandInterval = TimeSpan.FromMinutes(15);

    public IReadOnlyList<LoadSample> Samples { get; }

    /// <summary>Korak profila Δt u satima (15 min = 0,25 h).</summary>
    public double TimeStepHours { get; }

    /// <exception cref="ArgumentException">Profil nije ispravan; poruka kaže zašto.</exception>
    public LoadProfile(IEnumerable<LoadSample> samples)
    {
        var list = samples.ToList();

        // Korak se određuje iz prva dva uzorka, pa su potrebna bar dva.
        if (list.Count < 2)
            throw new ArgumentException("Profil mora imati bar dva uzorka.");

        TimeSpan step = list[1].Timestamp - list[0].Timestamp;
        if (step <= TimeSpan.Zero)
            throw new ArgumentException("Vremena u profilu moraju da rastu.");

        // Korak mora da „stane" ceo broj puta u 15 min (npr. 1, 3, 5 ili 15 min),
        // da bi svaki petnaestominutni interval imao isti broj celih uzoraka.
        if (DemandInterval.Ticks % step.Ticks != 0)
            throw new ArgumentException(
                $"Korak profila je {step.TotalMinutes} min; 15 min mora biti njegov celobrojni umnožak (npr. 1, 5 ili 15 min).");

        for (int i = 0; i < list.Count; i++)
        {
            if (i > 0 && list[i].Timestamp - list[i - 1].Timestamp != step)
                throw new ArgumentException(
                    $"Korak profila nije stalan: između {list[i - 1].Timestamp:s} i {list[i].Timestamp:s} nije {step.TotalMinutes} min.");

            if (!double.IsFinite(list[i].LoadKw) || list[i].LoadKw < 0)
                throw new ArgumentException($"Opterećenje u {list[i].Timestamp:s} mora biti nenegativan broj.");
        }

        Samples = list;
        TimeStepHours = step.TotalHours;
    }
}

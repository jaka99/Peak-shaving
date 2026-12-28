namespace PeakShaving.Core.Profiles;

/// <summary>
/// Jedan ubačeni vrh opterećenja: od trenutka Start, u trajanju DurationHours, opterećenju se dodaje
/// ExtraPowerKw (npr. pokretanje velikog treniranja AI modela). Vrhovi se zadaju tačno, a ne nasumično,
/// da bi svaki scenario imao baš ono ponašanje zbog koga je napravljen. Koristi ga LoadProfileGenerator.
/// </summary>
public sealed record LoadPeak
{
    public required DateTime Start { get; init; }

    /// <summary>Trajanje vrha [h].</summary>
    public required double DurationHours { get; init; }

    /// <summary>Snaga koja se dodaje opterećenju za vreme vrha [kW].</summary>
    public required double ExtraPowerKw { get; init; }
}

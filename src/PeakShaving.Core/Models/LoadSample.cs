namespace PeakShaving.Core.Models;

/// <summary>
/// Jedan uzorak profila opterećenja: trenutak i ukupna aktivna snaga opterećenja data centra.
/// Snaga važi za ceo korak koji počinje u tom trenutku. Čini listu u LoadProfile.
/// </summary>
public readonly record struct LoadSample(DateTime Timestamp, double LoadKw);

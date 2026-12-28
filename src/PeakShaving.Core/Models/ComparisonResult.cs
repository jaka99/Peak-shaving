namespace PeakShaving.Core.Models;

/// <summary>
/// Rezultat poređenja nad jednim profilom: simulacija bez upravljanja, simulacija sa upravljanjem
/// i pregled pokazatelja. Pravi ga SimulationComparison; ViewModel iz njega crta grafike
/// (vremenske serije) i puni tabelu (pregled).
/// </summary>
public sealed record ComparisonResult
{
    public required SimulationResult WithoutControl { get; init; }

    public required SimulationResult WithControl { get; init; }

    public required SimulationSummary Summary { get; init; }
}

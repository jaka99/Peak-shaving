namespace PeakShaving.Core.Models;

/// <summary>
/// Jedan scenario: sve što je potrebno da se simulacija pokrene — mreža, profil opterećenja i
/// parametri. Scenario za poređenje granica ima i listu granica. Pravi ga ScenarioReader iz
/// JSON fajla u data/scenarios/; učitava ga dugme „Učitaj scenario".
/// </summary>
public sealed record Scenario
{
    public required string Name { get; init; }

    public required string Description { get; init; }

    public required NetworkModel Network { get; init; }

    public required LoadProfile Profile { get; init; }

    public required SimulationParameters Parameters { get; init; }

    /// <summary>
    /// Granice [kW] za koje se isti profil pokreće više puta (scenario 5), ili null ako je
    /// scenario za jednu granicu (Parameters.GridLimitKw).
    /// </summary>
    public IReadOnlyList<double>? GridLimitsKw { get; init; }
}

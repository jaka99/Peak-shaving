namespace PeakShaving.Core.Models;

/// <summary>
/// Sve što se prikazuje posle simulacije: pokazatelji bez upravljanja i sa njim, neto ušteda i
/// spisak prekoračenja sa stanjem baterije na početku svakog. Pravi ga SummaryCalculator;
/// u fazi 6 ga prikazuje prozor, a u fazi 7 ulazi u izveštaj.
/// </summary>
public sealed record SimulationSummary
{
    public required ScenarioIndicators WithoutControl { get; init; }

    public required ScenarioIndicators WithControl { get; init; }

    public required SavingsBreakdown Savings { get; init; }

    /// <summary>Sva prekoračenja u periodu, hronološki.</summary>
    public required IReadOnlyList<ExceedanceEvent> Exceedances { get; init; }
}

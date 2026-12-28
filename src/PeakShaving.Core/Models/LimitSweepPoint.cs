namespace PeakShaving.Core.Models;

/// <summary>
/// Jedna tačka poređenja granica (scenario 5): granica i pregled pokazatelja za nju.
/// Pravi ga LimitSweep.
/// </summary>
public sealed record LimitSweepPoint
{
    /// <summary>Granica snage iz mreže za ovu tačku [kW].</summary>
    public required double GridLimitKw { get; init; }

    public required SimulationSummary Summary { get; init; }
}

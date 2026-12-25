namespace PeakShaving.Core.Models;

/// <summary>
/// Rezultat cele simulacije: niz koraka i parametri sa kojima je pokrenuta.
/// Pravi ga Simulator; koriste ga obračun (faza 4), prozor (faza 6) i izvoz u CSV (faza 7).
/// </summary>
public sealed record SimulationResult
{
    public required IReadOnlyList<SimulationStep> Steps { get; init; }

    public required SimulationParameters Parameters { get; init; }

    /// <summary>Trajanje jednog koraka Δt [h].</summary>
    public required double TimeStepHours { get; init; }
}

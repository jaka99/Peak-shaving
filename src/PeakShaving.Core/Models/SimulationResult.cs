namespace PeakShaving.Core.Models;

/// <summary>
/// Rezultat cele simulacije: niz koraka i parametri sa kojima je pokrenuta.
/// Pravi ga Simulator; koriste ga obračun i prozor.
/// </summary>
public sealed record SimulationResult
{
    public required IReadOnlyList<SimulationStep> Steps { get; init; }

    public required SimulationParameters Parameters { get; init; }

    /// <summary>Trajanje jednog koraka Δt [h].</summary>
    public required double TimeStepHours { get; init; }
}

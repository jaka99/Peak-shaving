using PeakShaving.Core.Models;

namespace PeakShaving.Core.Simulation;

/// <summary>
/// Lokalni agregat tokom simulacije. Pokriva deo prekoračenja koji baterija ne može,
/// najviše do svoje nominalne snage. Koristi ga PeakShavingController.
/// </summary>
public sealed class Generator
{
    public GeneratorParameters Parameters { get; }

    /// <exception cref="ArgumentException">Parametri agregata nisu ispravni.</exception>
    public Generator(GeneratorParameters parameters)
    {
        parameters.Validate();
        Parameters = parameters;
    }

    /// <summary>Snaga koju agregat daje [kW] kada se od njega traži <paramref name="requestedKw"/>.</summary>
    // P_gen = min(ostatak, P_gen_nom); agregat ne može da troši snagu, pa ni negativna vrednost nema smisla.
    public double Dispatch(double requestedKw) => Math.Clamp(requestedKw, 0.0, Parameters.NominalPowerKw);
}

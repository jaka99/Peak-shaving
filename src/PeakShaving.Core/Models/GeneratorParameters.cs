namespace PeakShaving.Core.Models;

/// <summary>
/// Parametri lokalnog agregata. Agregat pokriva deo prekoračenja koji baterija ne može,
/// najviše do svoje nominalne snage. Koriste ga SimulationParameters i, u fazi 3, kontroler.
/// </summary>
public sealed record GeneratorParameters
{
    /// <summary>Nominalna (najveća) snaga agregata P_gen_nom [kW].</summary>
    public required double NominalPowerKw { get; init; }

    /// <exception cref="ArgumentException">Snaga je negativna ili nije broj.</exception>
    public void Validate()
    {
        if (!(NominalPowerKw >= 0))
            throw new ArgumentException("Nominalna snaga agregata ne sme biti negativna.");
    }
}

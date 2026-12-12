namespace PeakShaving.Core.Models;

/// <summary>
/// Svi parametri jedne simulacije na jednom mestu: zadata granica snage iz mreže i parametri
/// baterije, agregata i cena. U fazi 6 ih skuplja ViewModel iz polja u prozoru i predaje simulatoru.
/// </summary>
public sealed record SimulationParameters
{
    /// <summary>Zadata granica snage preuzete iz mreže na napojnoj tački [kW].</summary>
    public required double GridLimitKw { get; init; }

    public required BatteryParameters Battery { get; init; }

    public required GeneratorParameters Generator { get; init; }

    public required PriceParameters Prices { get; init; }

    /// <exception cref="ArgumentException">Granica ili neki od delova nije ispravan.</exception>
    public void Validate()
    {
        if (!(GridLimitKw > 0))
            throw new ArgumentException("Granica snage iz mreže mora biti veća od 0 kW.");

        Battery.Validate();
        Generator.Validate();
        Prices.Validate();
    }
}

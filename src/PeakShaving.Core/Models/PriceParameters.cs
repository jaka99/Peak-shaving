namespace PeakShaving.Core.Models;

/// <summary>
/// Cene za obračun troškova, u dinarima: obračunska snaga, energija iz mreže i energija iz agregata.
/// Cena energije iz mreže može biti jedinstvena ili zadata tarifnim profilom (24 cene, po jedna
/// za svaki sat u danu). Koriste je SimulationParameters i obračun uštede u fazi 4.
/// </summary>
public sealed record PriceParameters
{
    public const int HoursPerDay = 24;

    /// <summary>Cena obračunske snage [din/kW mesečno].</summary>
    public required double DemandPriceRsdPerKwMonth { get; init; }

    /// <summary>Jedinstvena cena energije iz mreže [din/kWh]; važi kada nema tarifnog profila.</summary>
    public required double EnergyPriceRsdPerKwh { get; init; }

    /// <summary>Cena proizvodnje energije iz agregata [din/kWh] (gorivo, održavanje).</summary>
    public required double GeneratorPriceRsdPerKwh { get; init; }

    /// <summary>
    /// Tarifni profil: cena energije iz mreže [din/kWh] za sate 0–23. Ako je null, važi
    /// jedinstvena cena EnergyPriceRsdPerKwh.
    /// </summary>
    public IReadOnlyList<double>? HourlyEnergyPricesRsdPerKwh { get; init; }

    /// <summary>Cena energije iz mreže [din/kWh] za sat u kome je zadati trenutak.</summary>
    public double GetEnergyPriceRsdPerKwh(DateTime timestamp) =>
        HourlyEnergyPricesRsdPerKwh?[timestamp.Hour] ?? EnergyPriceRsdPerKwh;

    /// <exception cref="ArgumentException">Neka cena je negativna ili tarifni profil nema 24 vrednosti.</exception>
    public void Validate()
    {
        if (!(DemandPriceRsdPerKwMonth >= 0))
            throw new ArgumentException("Cena obračunske snage ne sme biti negativna.");
        if (!(EnergyPriceRsdPerKwh >= 0))
            throw new ArgumentException("Cena energije ne sme biti negativna.");
        if (!(GeneratorPriceRsdPerKwh >= 0))
            throw new ArgumentException("Cena energije iz agregata ne sme biti negativna.");

        if (HourlyEnergyPricesRsdPerKwh is { } tariff)
        {
            if (tariff.Count != HoursPerDay)
                throw new ArgumentException($"Tarifni profil mora imati {HoursPerDay} cene (po jednu za svaki sat), a ima {tariff.Count}.");
            if (tariff.Any(price => !(price >= 0)))
                throw new ArgumentException("Cene u tarifnom profilu ne smeju biti negativne.");
        }
    }
}

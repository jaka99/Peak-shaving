namespace PeakShaving.Core.Models;

/// <summary>
/// Parametri baterijskog sistema (BESS) koje korisnik zadaje pre simulacije.
/// Stanje baterije se u celom projektu vodi kao energija u kWh; granice napunjenosti su
/// zato takođe u kWh, a procenat (SoC %) se računa samo za prikaz.
/// Koriste ih SimulationParameters i, u fazi 3, baterija i kontroler.
/// </summary>
public sealed record BatteryParameters
{
    /// <summary>Nazivni kapacitet C [kWh].</summary>
    public required double CapacityKwh { get; init; }

    /// <summary>Najmanja dozvoljena energija E_min [kWh]; ispod nje se baterija ne prazni.</summary>
    public required double MinEnergyKwh { get; init; }

    /// <summary>Najveća dozvoljena energija E_max [kWh]; iznad nje se baterija ne puni.</summary>
    public required double MaxEnergyKwh { get; init; }

    /// <summary>Najveća snaga punjenja P_chg_max [kW], gledano sa strane mreže.</summary>
    public required double MaxChargePowerKw { get; init; }

    /// <summary>Najveća snaga pražnjenja P_dis_max [kW], gledano sa strane mreže.</summary>
    public required double MaxDischargePowerKw { get; init; }

    /// <summary>Stepen korisnosti punjenja η_chg (0–1]: deo energije iz mreže koji stigne u bateriju.</summary>
    public required double ChargeEfficiency { get; init; }

    /// <summary>Stepen korisnosti pražnjenja η_dis (0–1]: deo energije iz baterije koji stigne u mrežu.</summary>
    public required double DischargeEfficiency { get; init; }

    /// <summary>Energija na početku simulacije E₀ [kWh].</summary>
    public required double InitialEnergyKwh { get; init; }

    /// <exception cref="ArgumentException">Neki parametar nije u dozvoljenom opsegu.</exception>
    public void Validate()
    {
        // Uslovi su zapisani kao !(ispravno), da bi i NaN („nije broj") bio odbijen:
        // svako poređenje sa NaN je netačno.
        if (!(CapacityKwh > 0))
            throw new ArgumentException("Kapacitet baterije mora biti veći od 0 kWh.");
        if (!(MinEnergyKwh >= 0))
            throw new ArgumentException("Najmanja energija baterije ne sme biti negativna.");
        if (!(MinEnergyKwh < MaxEnergyKwh))
            throw new ArgumentException("Najmanja energija baterije mora biti manja od najveće (E_min < E_max).");
        if (!(MaxEnergyKwh <= CapacityKwh))
            throw new ArgumentException("Najveća energija baterije ne sme biti veća od kapaciteta (E_max ≤ C).");
        if (!(MaxChargePowerKw >= 0))
            throw new ArgumentException("Najveća snaga punjenja ne sme biti negativna.");
        if (!(MaxDischargePowerKw >= 0))
            throw new ArgumentException("Najveća snaga pražnjenja ne sme biti negativna.");
        // η = 0 bi značilo da se energija potpuno gubi (i deljenje nulom u formulama kontrolera).
        if (!(ChargeEfficiency > 0 && ChargeEfficiency <= 1))
            throw new ArgumentException("Stepen korisnosti punjenja mora biti u opsegu (0, 1].");
        if (!(DischargeEfficiency > 0 && DischargeEfficiency <= 1))
            throw new ArgumentException("Stepen korisnosti pražnjenja mora biti u opsegu (0, 1].");
        if (!(InitialEnergyKwh >= MinEnergyKwh && InitialEnergyKwh <= MaxEnergyKwh))
            throw new ArgumentException("Početna energija baterije mora biti između E_min i E_max.");
    }
}

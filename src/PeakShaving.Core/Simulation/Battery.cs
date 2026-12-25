using System.Globalization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.Simulation;

/// <summary>
/// Baterijski sistem (BESS) tokom simulacije: pamti trenutnu energiju E [kWh] i zna koliko najviše
/// sme da se prazni ili puni u jednom koraku. Snage punjenja i pražnjenja su gledane sa strane mreže,
/// a gubici u bateriji uračunavaju se kroz stepene korisnosti. Koristi je PeakShavingController.
/// </summary>
public sealed class Battery
{
    // Računanje sa decimalnim brojevima može dati npr. 39,99999999999999 umesto 40 kWh.
    // Odstupanje manje od ovoga smatra se zaokruživanjem i vraća se tačno na granicu.
    private const double RoundingToleranceKwh = 1e-9;

    // Ista ideja za snagu: tražena snaga sme da bude veća od dozvoljene samo za grešku zaokruživanja.
    private const double RoundingToleranceKw = 1e-9;

    public BatteryParameters Parameters { get; }

    /// <summary>Trenutna energija u bateriji E [kWh].</summary>
    public double EnergyKwh { get; private set; }

    // Stanje napunjenosti za prikaz: SoC = E / C · 100   [%]
    // E [kWh], C [kWh]. U proračunima se uvek koristi energija, nikad procenat.
    public double StateOfChargePercent => EnergyKwh / Parameters.CapacityKwh * 100.0;

    /// <exception cref="ArgumentException">Parametri baterije nisu ispravni.</exception>
    public Battery(BatteryParameters parameters)
    {
        parameters.Validate();
        Parameters = parameters;
        EnergyKwh = parameters.InitialEnergyKwh;
    }

    /// <summary>Najveća snaga pražnjenja [kW] u koraku od <paramref name="timeStepHours"/> sati.</summary>
    public double GetMaxDischargePowerKw(double timeStepHours)
    {
        // Dva odvojena ograničenja: snaga pretvarača i raspoloživa energija.
        // Energija: P = (E − E_min) · η_dis / Δt
        // E [kWh], η_dis bez jedinice, Δt [h] → P [kW]. Množi se sa η_dis jer od energije koja izađe
        // iz baterije samo deo η_dis stigne u mrežu.
        double energyLimitedKw = (EnergyKwh - Parameters.MinEnergyKwh) * Parameters.DischargeEfficiency / timeStepHours;
        return Math.Max(0.0, Math.Min(Parameters.MaxDischargePowerKw, energyLimitedKw));
    }

    /// <summary>Najveća snaga punjenja [kW] u koraku od <paramref name="timeStepHours"/> sati.</summary>
    public double GetMaxChargePowerKw(double timeStepHours)
    {
        // Energija: P = (E_max − E) / (η_chg · Δt)
        // E [kWh], Δt [h] → P [kW]. Deli se sa η_chg jer od snage uzete iz mreže samo deo η_chg uđe u bateriju.
        double energyLimitedKw = (Parameters.MaxEnergyKwh - EnergyKwh) / (Parameters.ChargeEfficiency * timeStepHours);
        return Math.Max(0.0, Math.Min(Parameters.MaxChargePowerKw, energyLimitedKw));
    }

    /// <exception cref="ArgumentOutOfRangeException">Snaga je negativna ili veća od dozvoljene.</exception>
    public void Discharge(double powerKw, double timeStepHours)
    {
        CheckPower(powerKw, GetMaxDischargePowerKw(timeStepHours), "pražnjenja");

        // E -= P_bat · Δt / η_dis
        // P [kW], Δt [h] → energija [kWh]. Iz baterije izađe više nego što stigne u mrežu.
        EnergyKwh -= powerKw * timeStepHours / Parameters.DischargeEfficiency;
        EnergyKwh = SnapToLimits(EnergyKwh);
    }

    /// <exception cref="ArgumentOutOfRangeException">Snaga je negativna ili veća od dozvoljene.</exception>
    public void Charge(double powerKw, double timeStepHours)
    {
        CheckPower(powerKw, GetMaxChargePowerKw(timeStepHours), "punjenja");

        // E += P_chg · Δt · η_chg
        // P [kW], Δt [h] → energija [kWh]. U bateriju uđe manje nego što je uzeto iz mreže.
        EnergyKwh += powerKw * timeStepHours * Parameters.ChargeEfficiency;
        EnergyKwh = SnapToLimits(EnergyKwh);
    }

    private static void CheckPower(double powerKw, double maxPowerKw, string what)
    {
        if (!(powerKw >= 0) || powerKw > maxPowerKw + RoundingToleranceKw)
            throw new ArgumentOutOfRangeException(nameof(powerKw),
                $"Snaga {what} {Format(powerKw)} kW nije dozvoljena; najviše je {Format(maxPowerKw)} kW.");
    }

    private double SnapToLimits(double energyKwh)
    {
        if (energyKwh < Parameters.MinEnergyKwh)
        {
            // Pošto je snaga već proverena u CheckPower, veće odstupanje bi značilo grešku u formuli.
            if (Parameters.MinEnergyKwh - energyKwh > RoundingToleranceKwh)
                throw new InvalidOperationException($"Energija baterije {Format(energyKwh)} kWh pala je ispod E_min.");
            return Parameters.MinEnergyKwh;
        }
        if (energyKwh > Parameters.MaxEnergyKwh)
        {
            if (energyKwh - Parameters.MaxEnergyKwh > RoundingToleranceKwh)
                throw new InvalidOperationException($"Energija baterije {Format(energyKwh)} kWh prešla je E_max.");
            return Parameters.MaxEnergyKwh;
        }
        return energyKwh;
    }

    private static string Format(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}

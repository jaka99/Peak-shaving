using PeakShaving.Core.Models;

namespace PeakShaving.Core.Economics;

/// <summary>
/// Računa energiju i troškove jedne simulacije i neto uštedu upravljanja u odnosu na slučaj bez
/// upravljanja, po formuli iz ključnih odluka u CLAUDE.md. Gubici u bateriji i vodovima su već
/// sadržani u energiji iz mreže, pa se ne oduzimaju ponovo. Koristi ga SummaryCalculator.
/// </summary>
public static class SavingsCalculator
{
    /// <summary>Energija preuzeta iz mreže [kWh].</summary>
    // E_mreža = Σ P_mreža,k · Δt     P [kW], Δt [h] → [kWh]
    public static double GetGridEnergyKwh(SimulationResult result) =>
        result.Steps.Sum(step => step.GridPowerKw * result.TimeStepHours);

    /// <summary>Trošak energije iz mreže [din].</summary>
    // Trošak = Σ P_mreža,k · Δt · c_energija(sat koraka k)     [kW · h · din/kWh = din]
    // Bez tarife je c_energija ista za sve korake; sa tarifom je to cena za sat u kome je korak.
    public static double GetEnergyCostRsd(SimulationResult result) =>
        result.Steps.Sum(step =>
            step.GridPowerKw * result.TimeStepHours * result.Parameters.Prices.GetEnergyPriceRsdPerKwh(step.Timestamp));

    /// <summary>Energija proizvedena u agregatu [kWh].</summary>
    // E_agregat = Σ P_gen,k · Δt     [kWh]
    public static double GetGeneratorEnergyKwh(SimulationResult result) =>
        result.Steps.Sum(step => step.GeneratorPowerKw * result.TimeStepHours);

    /// <exception cref="ArgumentException">Simulacije nisu urađene nad istim profilom.</exception>
    public static SavingsBreakdown Calculate(SimulationResult withoutControl, SimulationResult withControl)
    {
        SummaryCalculator.EnsureSameProfile(withoutControl, withControl);
        var prices = withControl.Parameters.Prices;

        // Trošak obračunske snage: P_obr · c_snaga     [kW · din/kW = din]
        // c_snaga je cena za obračunski mesec; ceo simulirani period se smatra jednim obračunskim periodom.
        double demandCostWithoutRsd = DemandCalculator.GetBillingDemandKw(withoutControl) * prices.DemandPriceRsdPerKwMonth;
        double demandCostWithRsd = DemandCalculator.GetBillingDemandKw(withControl) * prices.DemandPriceRsdPerKwMonth;

        // (E_mreža_bez − E_mreža_sa) · c_energija; sa tarifom se razlika troškova računa korak po korak.
        double energyCostSavingsRsd = GetEnergyCostRsd(withoutControl) - GetEnergyCostRsd(withControl);

        // E_agregat · c_agregat     [kWh · din/kWh = din]
        double generatorCostRsd = GetGeneratorEnergyKwh(withControl) * prices.GeneratorPriceRsdPerKwh;

        // Neto ušteda = (P_obr_bez − P_obr_sa)·c_snaga + (E_mreža_bez − E_mreža_sa)·c_energija − E_agregat·c_agregat
        double demandCostSavingsRsd = demandCostWithoutRsd - demandCostWithRsd;
        return new SavingsBreakdown
        {
            DemandCostWithoutControlRsd = demandCostWithoutRsd,
            DemandCostWithControlRsd = demandCostWithRsd,
            DemandCostSavingsRsd = demandCostSavingsRsd,
            EnergyCostSavingsRsd = energyCostSavingsRsd,
            GeneratorCostRsd = generatorCostRsd,
            NetSavingsRsd = demandCostSavingsRsd + energyCostSavingsRsd - generatorCostRsd,
        };
    }
}

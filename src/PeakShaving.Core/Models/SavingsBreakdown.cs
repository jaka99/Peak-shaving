namespace PeakShaving.Core.Models;

/// <summary>
/// Neto ušteda upravljanja u odnosu na slučaj bez upravljanja, rastavljena na delove:
/// ušteda na obračunskoj snazi, ušteda na energiji iz mreže i trošak agregata.
/// Pravi je SavingsCalculator.
/// </summary>
public sealed record SavingsBreakdown
{
    /// <summary>Trošak obračunske snage bez upravljanja [din]: P_obr_bez · c_snaga.</summary>
    public required double DemandCostWithoutControlRsd { get; init; }

    /// <summary>Trošak obračunske snage sa upravljanjem [din]: P_obr_sa · c_snaga.</summary>
    public required double DemandCostWithControlRsd { get; init; }

    /// <summary>(P_obr_bez − P_obr_sa) · c_snaga [din].</summary>
    public required double DemandCostSavingsRsd { get; init; }

    /// <summary>Trošak energije iz mreže bez upravljanja minus sa upravljanjem [din].</summary>
    public required double EnergyCostSavingsRsd { get; init; }

    /// <summary>E_agregat · c_agregat [din].</summary>
    public required double GeneratorCostRsd { get; init; }

    /// <summary>Neto ušteda = ušteda na snazi + ušteda na energiji − trošak agregata [din].</summary>
    public required double NetSavingsRsd { get; init; }
}

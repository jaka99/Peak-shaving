using PeakShaving.Core.Models;

namespace PeakShaving.Core.Economics;

/// <summary>
/// Pokreće isti profil za više vrednosti granice (scenario 5) i za svaku vraća pregled pokazatelja.
/// Tako se vidi kako izbor granice utiče na obračunsku snagu, nepokrivena prekoračenja i uštedu.
/// Koriste ga testovi scenarija i ViewModel.
/// </summary>
public static class LimitSweep
{
    /// <param name="gridLimitsKw">Granice [kW], redom kojim će biti u rezultatu.</param>
    /// <exception cref="ArgumentException">Lista je prazna ili parametri nisu ispravni.</exception>
    public static IReadOnlyList<LimitSweepPoint> Run(
        LoadProfile profile, NetworkModel network, SimulationParameters parameters, IEnumerable<double> gridLimitsKw)
    {
        var limits = gridLimitsKw.ToList();
        if (limits.Count == 0)
            throw new ArgumentException("Potrebna je bar jedna granica.");

        // Za svaku granicu se ponovo pokreću obe simulacije sa istim početnim stanjem baterije (E₀),
        // tako da tačke međusobno ne zavise. Bez upravljanja rezultat ne zavisi od granice, ali se
        // ponovo računa da bi svaki pregled bio napravljen na isti način kao kod jedne simulacije.
        return limits
            .Select(limitKw => new LimitSweepPoint
            {
                GridLimitKw = limitKw,
                Summary = SimulationComparison.Run(profile, network, parameters with { GridLimitKw = limitKw }).Summary,
            })
            .ToList();
    }
}

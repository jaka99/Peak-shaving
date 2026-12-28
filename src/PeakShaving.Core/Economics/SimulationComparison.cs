using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;

namespace PeakShaving.Core.Economics;

/// <summary>
/// Pokreće obe simulacije nad istim profilom — bez upravljanja i sa upravljanjem — i od njih pravi
/// pregled pokazatelja. Ovo je jedan poziv koji ViewModel koristi za dugme „Pokreni simulaciju",
/// da u App ne bi bilo ni koraka proračuna. Koriste ga i LimitSweep i testovi scenarija.
/// </summary>
public static class SimulationComparison
{
    /// <exception cref="ArgumentException">Parametri nisu ispravni.</exception>
    public static ComparisonResult Run(LoadProfile profile, NetworkModel network, SimulationParameters parameters)
    {
        var withoutControl = Simulator.RunWithoutControl(profile, network, parameters);
        var withControl = Simulator.Run(profile, network, parameters);

        return new ComparisonResult
        {
            WithoutControl = withoutControl,
            WithControl = withControl,
            Summary = SummaryCalculator.Create(withoutControl, withControl),
        };
    }
}

using PeakShaving.Core.Models;

namespace PeakShaving.Core.PowerFlow;

/// <summary>
/// Raspoređuje ukupno opterećenje data centra iz profila po čvorovima mreže, prema udelu
/// (loadShare) i faktoru snage svakog čvora. Rezultat je ulaz u RadialPowerFlow.
/// U fazi 3 simulator ovo poziva u svakom koraku i dodaje injekciju baterije i agregata.
/// </summary>
public static class LoadDistribution
{
    /// <summary>Snaga za svaki čvor mreže, uključujući i one bez opterećenja (sa nulom).</summary>
    public static Dictionary<int, NodePower> Distribute(NetworkModel network, double totalLoadKw)
    {
        var powers = new Dictionary<int, NodePower>();
        foreach (var node in network.Nodes)
        {
            // Aktivna snaga čvora: P_i = loadShare_i · P_ukupno
            // loadShare bez jedinice (0–1), P [kW]
            double activePowerKw = node.LoadShare * totalLoadKw;

            // Reaktivna snaga čvora: Q_i = P_i · tan(arccos(cos φ_i))
            // P [kW], Q [kvar]
            double reactivePowerKvar = activePowerKw * node.ReactivePowerFactor;

            powers[node.Id] = new NodePower(activePowerKw, reactivePowerKvar);
        }
        return powers;
    }
}

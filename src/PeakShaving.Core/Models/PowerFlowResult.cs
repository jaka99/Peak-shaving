namespace PeakShaving.Core.Models;

/// <summary>
/// Rezultat jednog proračuna tokova snaga: tokovi i gubici po vodovima, naponi čvorova i
/// snaga na napojnoj tački. Pravi ga RadialPowerFlow; u fazi 3 kontroler iz njega čita
/// snagu na korenu, a simulator pamti napone i gubitke za grafike.
/// </summary>
public sealed class PowerFlowResult
{
    private readonly Dictionary<int, BranchFlow> _branchFlowsByToNodeId;

    public IReadOnlyList<BranchFlow> BranchFlows { get; }

    /// <summary>Napon svakog čvora [kV], po oznaci čvora.</summary>
    public IReadOnlyDictionary<int, double> NodeVoltagesKv { get; }

    /// <summary>Aktivna snaga preuzeta iz javne mreže na napojnoj tački [kW].</summary>
    public double RootActivePowerKw { get; }

    /// <summary>Reaktivna snaga preuzeta iz javne mreže na napojnoj tački [kvar].</summary>
    public double RootReactivePowerKvar { get; }

    /// <summary>Zbir gubitaka aktivne snage u svim vodovima [kW].</summary>
    public double TotalActiveLossKw { get; }

    /// <summary>Zbir gubitaka reaktivne snage u svim vodovima [kvar].</summary>
    public double TotalReactiveLossKvar { get; }

    /// <summary>Koliko puta su ponovljeni povratni i prolaz unapred.</summary>
    public int Iterations { get; }

    public PowerFlowResult(
        IReadOnlyList<BranchFlow> branchFlows,
        IReadOnlyDictionary<int, double> nodeVoltagesKv,
        double rootActivePowerKw,
        double rootReactivePowerKvar,
        int iterations)
    {
        BranchFlows = branchFlows;
        NodeVoltagesKv = nodeVoltagesKv;
        RootActivePowerKw = rootActivePowerKw;
        RootReactivePowerKvar = rootReactivePowerKvar;
        Iterations = iterations;
        TotalActiveLossKw = branchFlows.Sum(b => b.ActiveLossKw);
        TotalReactiveLossKvar = branchFlows.Sum(b => b.ReactiveLossKvar);
        _branchFlowsByToNodeId = branchFlows.ToDictionary(b => b.ToNodeId);
    }

    /// <summary>Tok kroz vod koji ulazi u zadati čvor (svaki čvor osim korena ima tačno jedan takav vod).</summary>
    public BranchFlow GetBranchFlow(int toNodeId) => _branchFlowsByToNodeId[toNodeId];
}

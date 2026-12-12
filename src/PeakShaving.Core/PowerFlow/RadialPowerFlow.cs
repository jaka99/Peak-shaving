using System.Globalization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.PowerFlow;

/// <summary>
/// Proračun tokova snaga u radijalnoj mreži metodom sumiranja snaga (backward/forward sweep sa snagama).
/// Za zadate snage u čvorovima računa tokove i gubitke u vodovima, napone čvorova i snagu na napojnoj
/// tački. Algoritam je tačno onaj iz ključnih odluka u CLAUDE.md. U fazi 3 ga u svakom koraku
/// simulacije poziva kontroler, da bi izmerio snagu preuzetu iz mreže.
/// </summary>
public sealed class RadialPowerFlow
{
    /// <summary>Najviše ponavljanja povratnog i prolaza unapred pre nego što se proračun proglasi neuspešnim.</summary>
    public const int MaxIterations = 50;

    /// <summary>Proračun je gotov kada se nijedan napon ne promeni relativno više od ovoga između dve iteracije.</summary>
    public const double VoltageTolerance = 1e-6;

    private readonly NetworkModel _network;

    // Redosled od korena ka listovima (roditelj pre dece) za prolaz unapred.
    private readonly IReadOnlyList<Node> _topDownOrder;

    public RadialPowerFlow(NetworkModel network)
    {
        _network = network;
        _topDownOrder = network.BottomUpOrder.Reverse().ToList();
    }

    /// <summary>
    /// Računa tokove snaga. Čvor koji nije naveden u <paramref name="nodePowers"/> nema ni potrošnju ni injekciju.
    /// </summary>
    /// <exception cref="ArgumentException">Snaga je zadata za nepostojeći čvor ili za koren.</exception>
    /// <exception cref="InvalidOperationException">Napon nekog čvora pao je na nulu ili ispod, ili proračun ne konvergira.</exception>
    public PowerFlowResult Solve(IReadOnlyDictionary<int, NodePower> nodePowers)
    {
        var state = new SweepState(_network, nodePowers);

        for (int iteration = 1; iteration <= MaxIterations; iteration++)
        {
            BackwardSweep(state);
            double maxRelativeChange = ForwardSweep(state);

            if (maxRelativeChange < VoltageTolerance)
                return BuildResult(state, iteration);
        }

        throw new InvalidOperationException(
            $"Tokovi snaga nisu konvergirali posle {MaxIterations} iteracija. " +
            "Opterećenje je verovatno preveliko za ovu mrežu (napon bi pao ispod granice stabilnosti).");
    }

    /// <summary>
    /// Radi tačno zadati broj iteracija, bez provere konvergencije. Služi samo testovima,
    /// da bi se rezultati posle 1. i 2. iteracije uporedili sa ručno izračunatom tabelom u PLAN.md.
    /// </summary>
    internal PowerFlowResult SolveWithFixedIterations(IReadOnlyDictionary<int, NodePower> nodePowers, int iterations)
    {
        var state = new SweepState(_network, nodePowers);
        for (int i = 0; i < iterations; i++)
        {
            BackwardSweep(state);
            ForwardSweep(state);
        }
        return BuildResult(state, iterations);
    }

    // Korak 2: unazad, od listova ka korenu. Za vod k koji završava u čvoru i:
    // snaga na kraju voda je potrošnja čvora i plus sve što iz čvora i odlazi dalje, ka njegovoj deci.
    private void BackwardSweep(SweepState state)
    {
        foreach (var node in _network.BottomUpOrder)
        {
            if (node.Id == _network.Root.Id)
                continue;

            var power = state.NodePowers.GetValueOrDefault(node.Id);

            // P_kraj = P_i + Σ P_početak vodova koji izlaze iz čvora i   [kW]
            // Q_kraj = Q_i + Σ Q_početak vodova koji izlaze iz čvora i   [kvar]
            // Zbog redosleda BottomUpOrder, P_početak vodova ka deci je već izračunat u ovoj iteraciji.
            double receivingP = power.ActivePowerKw;
            double receivingQ = power.ReactivePowerKvar;
            foreach (var child in _network.GetChildren(node.Id))
            {
                receivingP += state.SendingActivePowerKw[child.Id];
                receivingQ += state.SendingReactivePowerKvar[child.Id];
            }

            var branch = _network.GetBranchToParent(node.Id)!;
            double voltageKv = state.VoltagesKv[node.Id];

            // Gubici u vodu: ΔP = R · (P_kraj² + Q_kraj²) / U_i²,  ΔQ = X · (P_kraj² + Q_kraj²) / U_i²
            // R, X [Ω], P [kW], Q [kvar], U_i [kV] (napon na kraju voda iz prethodne iteracije)
            // → rezultat je u W, pa se preračunava u kW (odnosno kvar za ΔQ).
            double apparentSquared = receivingP * receivingP + receivingQ * receivingQ;
            double activeLossKw = UnitConversion.WattsToKilowatts(branch.ResistanceOhm * apparentSquared / (voltageKv * voltageKv));
            double reactiveLossKvar = UnitConversion.WattsToKilowatts(branch.ReactanceOhm * apparentSquared / (voltageKv * voltageKv));

            state.ReceivingActivePowerKw[node.Id] = receivingP;
            state.ReceivingReactivePowerKvar[node.Id] = receivingQ;
            state.ActiveLossKw[node.Id] = activeLossKw;
            state.ReactiveLossKvar[node.Id] = reactiveLossKvar;

            // P_početak = P_kraj + ΔP,  Q_početak = Q_kraj + ΔQ   [kW], [kvar]
            state.SendingActivePowerKw[node.Id] = receivingP + activeLossKw;
            state.SendingReactivePowerKvar[node.Id] = receivingQ + reactiveLossKvar;
        }
    }

    // Korak 3: unapred, od korena ka listovima. Vraća najveću relativnu promenu napona u ovoj iteraciji.
    private double ForwardSweep(SweepState state)
    {
        double maxRelativeChange = 0;

        foreach (var node in _topDownOrder)
        {
            if (node.Id == _network.Root.Id)
                continue;

            var branch = _network.GetBranchToParent(node.Id)!;
            // Roditelj je već obrađen u ovom prolazu (ili je koren), pa je njegov napon nov.
            double parentVoltageKv = state.VoltagesKv[branch.FromNodeId];

            // Pad napona: ΔU = (P_početak · R + Q_početak · X) / U_roditelj
            // P [kW], Q [kvar], R, X [Ω], U [kV] → rezultat je u V, pa se preračunava u kV.
            double dropKv = UnitConversion.VoltsToKilovolts(
                (state.SendingActivePowerKw[node.Id] * branch.ResistanceOhm
                 + state.SendingReactivePowerKvar[node.Id] * branch.ReactanceOhm) / parentVoltageKv);

            // U_i = U_roditelj − ΔU   [kV]
            double newVoltageKv = parentVoltageKv - dropKv;

            // Fizički besmislen napon znači da mreža ne može da prenese tu snagu; dalje računanje
            // bi delilo nulom ili davalo pogrešne brojeve, pa se odmah prekida.
            if (!(newVoltageKv > 0))
                throw new InvalidOperationException(
                    $"Tokovi snaga: napon čvora {node.Id} pao je na {newVoltageKv.ToString("0.###", CultureInfo.InvariantCulture)} kV. " +
                    "Opterećenje je preveliko za ovu mrežu.");

            // Relativna promena u odnosu na napon istog čvora iz prethodne iteracije.
            double oldVoltageKv = state.VoltagesKv[node.Id];
            maxRelativeChange = Math.Max(maxRelativeChange, Math.Abs(newVoltageKv - oldVoltageKv) / oldVoltageKv);

            state.VoltagesKv[node.Id] = newVoltageKv;
        }

        return maxRelativeChange;
    }

    private PowerFlowResult BuildResult(SweepState state, int iterations)
    {
        var branchFlows = _network.Branches
            .Select(branch => new BranchFlow
            {
                FromNodeId = branch.FromNodeId,
                ToNodeId = branch.ToNodeId,
                SendingActivePowerKw = state.SendingActivePowerKw[branch.ToNodeId],
                SendingReactivePowerKvar = state.SendingReactivePowerKvar[branch.ToNodeId],
                ReceivingActivePowerKw = state.ReceivingActivePowerKw[branch.ToNodeId],
                ReceivingReactivePowerKvar = state.ReceivingReactivePowerKvar[branch.ToNodeId],
                ActiveLossKw = state.ActiveLossKw[branch.ToNodeId],
                ReactiveLossKvar = state.ReactiveLossKvar[branch.ToNodeId],
            })
            .ToList();

        // Korak 5: snaga na napojnoj tački = zbir P_početak (i Q_početak) svih vodova koji izlaze iz korena.
        var rootChildren = _network.GetChildren(_network.Root.Id);
        double rootActivePowerKw = rootChildren.Sum(child => state.SendingActivePowerKw[child.Id]);
        double rootReactivePowerKvar = rootChildren.Sum(child => state.SendingReactivePowerKvar[child.Id]);

        return new PowerFlowResult(
            branchFlows,
            new Dictionary<int, double>(state.VoltagesKv),
            rootActivePowerKw,
            rootReactivePowerKvar,
            iterations);
    }

    /// <summary>
    /// Međurezultati jednog proračuna. Vrednosti vodova čuvaju se po oznaci čvora u koji vod ulazi,
    /// jer svaki čvor osim korena ima tačno jedan takav vod.
    /// </summary>
    private sealed class SweepState
    {
        public IReadOnlyDictionary<int, NodePower> NodePowers { get; }
        public Dictionary<int, double> VoltagesKv { get; } = new();
        public Dictionary<int, double> SendingActivePowerKw { get; } = new();
        public Dictionary<int, double> SendingReactivePowerKvar { get; } = new();
        public Dictionary<int, double> ReceivingActivePowerKw { get; } = new();
        public Dictionary<int, double> ReceivingReactivePowerKvar { get; } = new();
        public Dictionary<int, double> ActiveLossKw { get; } = new();
        public Dictionary<int, double> ReactiveLossKvar { get; } = new();

        public SweepState(NetworkModel network, IReadOnlyDictionary<int, NodePower> nodePowers)
        {
            foreach (var (nodeId, power) in nodePowers)
            {
                if (!network.Nodes.Any(n => n.Id == nodeId))
                    throw new ArgumentException($"Tokovi snaga: snaga je zadata za čvor {nodeId}, koji ne postoji u mreži.");

                // Snaga na napojnoj tački računa se iz tokova vodova koji izlaze iz korena (korak 5),
                // pa bi snaga zadata u samom korenu bila izostavljena.
                if (nodeId == network.Root.Id && (power.ActivePowerKw != 0 || power.ReactivePowerKvar != 0))
                    throw new ArgumentException("Tokovi snaga: u korenu (napojnoj tački) ne sme biti zadata snaga.");
            }
            NodePowers = nodePowers;

            // Korak 1: početni naponi svih čvorova jednaki su naponu korena U0.
            foreach (var node in network.Nodes)
                VoltagesKv[node.Id] = network.RootVoltageKv;
        }
    }
}

using System.Globalization;

namespace PeakShaving.Core.Models;

/// <summary>
/// Model radijalne mreže mikromreže: napon korena, čvorovi i vodovi. Pri pravljenju proverava
/// da je mreža zaista radijalna i ispravna, pa ostatak programa može da se osloni na to.
/// Daje i redosled obilaska od listova ka korenu, koji treba povratnom prolazu metode
/// sumiranja snaga. Pravi ga NetworkReader iz JSON-a, a testovi i direktno u kodu.
/// </summary>
public sealed class NetworkModel
{
    // Tolerancija za zbir udela opterećenja; brojevi kao 0,35 nisu tačno zapisivi u double,
    // pa zbir 0,35 + 0,30 + 0,25 + 0,10 može biti 1,0000000000000002.
    private const double LoadShareTolerance = 1e-6;

    private readonly Dictionary<int, Node> _nodesById;
    private readonly Dictionary<int, Branch> _branchToParentByNodeId;
    private readonly Dictionary<int, List<Node>> _childrenByNodeId;

    public double RootVoltageKv { get; }

    public IReadOnlyList<Node> Nodes { get; }

    public IReadOnlyList<Branch> Branches { get; }

    public Node Root { get; }

    /// <summary>
    /// Svi čvorovi poređani tako da svaki čvor dolazi pre svog roditelja; koren je poslednji.
    /// </summary>
    public IReadOnlyList<Node> BottomUpOrder { get; }

    /// <exception cref="ArgumentException">Mreža nije ispravna; poruka kaže zašto.</exception>
    public NetworkModel(double rootVoltageKv, IEnumerable<Node> nodes, IEnumerable<Branch> branches)
    {
        if (!(rootVoltageKv > 0))
            throw new ArgumentException($"Napon korena mora biti veći od 0 kV, a zadat je {Format(rootVoltageKv)} kV.");

        Nodes = nodes.ToList();
        Branches = branches.ToList();

        if (Nodes.Count == 0)
            throw new ArgumentException("Mreža nema nijedan čvor.");

        // Redosled provera je bitan: svaka sledeća pretpostavlja da su prethodne prošle
        // (npr. traženje ciklusa pretpostavlja da svaki čvor ima najviše jednog roditelja).
        _nodesById = BuildNodeIndex(Nodes);
        _branchToParentByNodeId = BuildBranchIndex(Branches, _nodesById);
        Root = FindSingleRoot(Nodes, _branchToParentByNodeId);

        _childrenByNodeId = Nodes.ToDictionary(n => n.Id, _ => new List<Node>());
        foreach (var branch in Branches)
            _childrenByNodeId[branch.FromNodeId].Add(_nodesById[branch.ToNodeId]);

        BottomUpOrder = BuildBottomUpOrder();

        ValidateLoads();
        ValidateSources();

        RootVoltageKv = rootVoltageKv;
    }

    public Node GetNode(int nodeId) =>
        _nodesById.TryGetValue(nodeId, out var node)
            ? node
            : throw new KeyNotFoundException($"Čvor {nodeId} ne postoji u mreži.");

    /// <summary>Vod koji ulazi u čvor (od roditelja); za koren vraća null.</summary>
    public Branch? GetBranchToParent(int nodeId) =>
        _branchToParentByNodeId.GetValueOrDefault(nodeId);

    public IReadOnlyList<Node> GetChildren(int nodeId) => _childrenByNodeId[nodeId];

    private static Dictionary<int, Node> BuildNodeIndex(IReadOnlyList<Node> nodes)
    {
        var index = new Dictionary<int, Node>();
        foreach (var node in nodes)
        {
            if (!index.TryAdd(node.Id, node))
                throw new ArgumentException($"Čvor sa oznakom {node.Id} se pojavljuje više puta.");
        }
        return index;
    }

    private static Dictionary<int, Branch> BuildBranchIndex(IReadOnlyList<Branch> branches, Dictionary<int, Node> nodesById)
    {
        var branchToParent = new Dictionary<int, Branch>();
        foreach (var branch in branches)
        {
            string name = $"Vod {branch.FromNodeId}–{branch.ToNodeId}";

            if (!nodesById.ContainsKey(branch.FromNodeId))
                throw new ArgumentException($"{name}: roditeljski čvor {branch.FromNodeId} ne postoji.");
            if (!nodesById.ContainsKey(branch.ToNodeId))
                throw new ArgumentException($"{name}: čvor {branch.ToNodeId} ne postoji.");
            if (branch.FromNodeId == branch.ToNodeId)
                throw new ArgumentException($"{name}: čvor ne može biti sam sebi roditelj.");
            if (!(branch.ResistanceOhm >= 0) || !(branch.ReactanceOhm >= 0))
                throw new ArgumentException($"{name}: R i X ne smeju biti negativni.");

            // Radijalna mreža: u svaki čvor ulazi najviše jedan vod (jedan roditelj).
            if (!branchToParent.TryAdd(branch.ToNodeId, branch))
                throw new ArgumentException(
                    $"U čvor {branch.ToNodeId} ulazi više od jednog voda, pa mreža nije radijalna.");
        }
        return branchToParent;
    }

    private static Node FindSingleRoot(IReadOnlyList<Node> nodes, Dictionary<int, Branch> branchToParent)
    {
        var roots = nodes.Where(n => !branchToParent.ContainsKey(n.Id)).ToList();

        if (roots.Count == 0)
            throw new ArgumentException("Mreža nema koren (čvor bez roditelja); svi čvorovi su u ciklusu.");
        if (roots.Count > 1)
            throw new ArgumentException(
                $"Mreža mora imati tačno jedan koren, a pronađeno je {roots.Count} korena " +
                $"(čvorovi bez roditelja): {string.Join(", ", roots.Select(r => r.Id))}.");

        return roots[0];
    }

    private List<Node> BuildBottomUpOrder()
    {
        // Obilazak u širinu od korena daje redosled u kome je svaki roditelj pre svoje dece.
        // Obrnut redosled je onda „deca pre roditelja", što treba povratnom prolazu.
        var topDown = new List<Node> { Root };
        for (int i = 0; i < topDown.Count; i++)
            topDown.AddRange(_childrenByNodeId[topDown[i].Id]);

        // Čvor do kog se od korena ne može doći: pošto svaki čvor ima tačno jednog roditelja
        // i koren je jedini čvor bez roditelja, put naviše od takvog čvora mora da se zatvori u krug.
        if (topDown.Count < Nodes.Count)
        {
            var reached = topDown.Select(n => n.Id).ToHashSet();
            var unreachable = Nodes.Where(n => !reached.Contains(n.Id)).Select(n => n.Id).ToList();
            throw new ArgumentException(
                $"Čvorovi {string.Join(", ", unreachable)} nisu povezani sa korenom. " +
                $"Postoji ciklus: {DescribeCycle(unreachable[0])}.");
        }

        topDown.Reverse();
        return topDown;
    }

    // Ide od čvora naviše, roditelj po roditelj, dok ne naiđe na čvor koji je već video.
    private string DescribeCycle(int startNodeId)
    {
        var path = new List<int>();
        int current = startNodeId;
        while (!path.Contains(current))
        {
            path.Add(current);
            current = _branchToParentByNodeId[current].FromNodeId;
        }
        var cycle = path.Skip(path.IndexOf(current)).Append(current);
        return string.Join(" → ", cycle);
    }

    private void ValidateLoads()
    {
        foreach (var node in Nodes)
        {
            if (!(node.LoadShare >= 0 && node.LoadShare <= 1))
                throw new ArgumentException($"Čvor {node.Id}: loadShare mora biti između 0 i 1, a iznosi {Format(node.LoadShare)}.");
            if (!(node.PowerFactor > 0 && node.PowerFactor <= 1))
                throw new ArgumentException($"Čvor {node.Id}: faktor snage mora biti u opsegu (0, 1], a iznosi {Format(node.PowerFactor)}.");
        }

        // Snaga na napojnoj tački računa se kao zbir snaga vodova koji izlaze iz korena,
        // pa opterećenje u samom korenu ne bi ušlo u proračun.
        if (Root.LoadShare != 0)
            throw new ArgumentException($"Koren (čvor {Root.Id}) je napojna tačka i ne sme imati opterećenje (loadShare mora biti 0).");

        double sum = Nodes.Sum(n => n.LoadShare);
        if (Math.Abs(sum - 1.0) > LoadShareTolerance)
            throw new ArgumentException($"Zbir udela opterećenja (loadShare) mora biti 1, a iznosi {Format(sum)}.");
    }

    private void ValidateSources()
    {
        // Specifikacija predviđa jedan baterijski sistem i jedan agregat.
        var batteryNodes = Nodes.Where(n => n.HasBattery).ToList();
        if (batteryNodes.Count != 1)
            throw new ArgumentException($"Mreža mora imati tačno jedan čvor sa baterijom (hasBattery), a ima {batteryNodes.Count}.");

        var generatorNodes = Nodes.Where(n => n.HasGenerator).ToList();
        if (generatorNodes.Count != 1)
            throw new ArgumentException($"Mreža mora imati tačno jedan čvor sa agregatom (hasGenerator), a ima {generatorNodes.Count}.");

        // Iz istog razloga kao kod opterećenja: injekcija u korenu ne bi uticala na snagu iz mreže.
        if (Root.HasBattery || Root.HasGenerator)
            throw new ArgumentException("Baterija i agregat ne mogu biti u korenu (napojnoj tački).");
    }

    private static string Format(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}

using System.Globalization;
using PeakShaving.Core.IO;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.IO;

/// <summary>
/// Testovi čitanja mreže iz JSON-a i provere njene ispravnosti. Polazi se od primera
/// mreže iz faze 5 u PLAN.md (koren + 5 čvorova), pa se u svakom testu kvari jedna stvar.
/// </summary>
public class NetworkReaderTests
{
    // Primer mreže iz PLAN.md (faza 5):
    // 0 napojna tačka
    // └── 1 glavna sabirnica (baterija + agregat)
    //     ├── 2 serverska hala A
    //     ├── 3 serverska hala B
    //     │   └── 5 pomoćna potrošnja
    //     └── 4 rashladni sistem
    private const string RootNode = """{ "id": 0, "name": "Napojna tačka" }""";

    private const string MainBusNode =
        """
        { "id": 1, "name": "Glavna sabirnica", "parentId": 0,
          "resistanceOhm": 0.05, "reactanceOhm": 0.15,
          "loadShare": 0.0, "powerFactor": 1.0,
          "hasBattery": true, "hasGenerator": true }
        """;

    private static string LoadNode(int id, int? parentId, double loadShare) =>
        string.Create(CultureInfo.InvariantCulture,
            $$"""
            { "id": {{id}}, "name": "Čvor {{id}}", "parentId": {{(parentId?.ToString() ?? "null")}},
              "resistanceOhm": 0.40, "reactanceOhm": 0.30,
              "loadShare": {{loadShare}}, "powerFactor": 0.95 }
            """);

    private static string Network(params string[] nodes) =>
        $$"""
        { "rootVoltageKv": 10.0,
          "nodes": [ {{string.Join(",\n", nodes)}} ] }
        """;

    private static string ExampleNetwork() => Network(
        RootNode,
        MainBusNode,
        LoadNode(2, parentId: 1, loadShare: 0.35),
        LoadNode(3, parentId: 1, loadShare: 0.30),
        LoadNode(4, parentId: 1, loadShare: 0.25),
        LoadNode(5, parentId: 3, loadShare: 0.10));

    private static NetworkModel Read(string json) => NetworkReader.Read(new StringReader(json));

    [Fact]
    public void Read_ExampleNetwork_LoadsNodesAndBranches()
    {
        var network = Read(ExampleNetwork());

        Assert.Equal(10.0, network.RootVoltageKv);
        Assert.Equal(6, network.Nodes.Count);
        Assert.Equal(5, network.Branches.Count);   // svaki čvor osim korena ima tačno jedan vod
        Assert.Equal(0, network.Root.Id);

        // Parametri voda zapisani uz čvor 1 pripadaju vodu 0–1.
        var branch01 = network.GetBranchToParent(1)!;
        Assert.Equal(0, branch01.FromNodeId);
        Assert.Equal(1, branch01.ToNodeId);
        Assert.Equal(0.05, branch01.ResistanceOhm);
        Assert.Equal(0.15, branch01.ReactanceOhm);

        Assert.Null(network.GetBranchToParent(0));   // koren nema vod ka roditelju

        var mainBus = network.GetNode(1);
        Assert.True(mainBus.HasBattery);
        Assert.True(mainBus.HasGenerator);
        Assert.Equal(0.95, network.GetNode(5).PowerFactor);
    }

    [Fact]
    public void Read_ExampleNetwork_ChildrenAreCorrect()
    {
        var network = Read(ExampleNetwork());

        Assert.Equal([2, 3, 4], network.GetChildren(1).Select(n => n.Id).Order());
        Assert.Equal([5], network.GetChildren(3).Select(n => n.Id));
        Assert.Empty(network.GetChildren(5));
    }

    [Fact]
    public void BottomUpOrder_EveryNodeComesBeforeItsParent_RootIsLast()
    {
        var network = Read(ExampleNetwork());
        var order = network.BottomUpOrder.Select(n => n.Id).ToList();

        // Svi čvorovi su obuhvaćeni, svaki tačno jednom.
        Assert.Equal([0, 1, 2, 3, 4, 5], order.Order());

        // Za povratni prolaz (faza 2): kada se obrađuje čvor, svi njegovi potomci su već obrađeni.
        foreach (var branch in network.Branches)
        {
            Assert.True(order.IndexOf(branch.ToNodeId) < order.IndexOf(branch.FromNodeId),
                $"Čvor {branch.ToNodeId} mora doći pre svog roditelja {branch.FromNodeId}.");
        }

        Assert.Equal(0, order[^1]);
    }

    [Fact]
    public void Read_TwoRoots_IsRejected()
    {
        // Čvor 6 nema roditelja, pa bi bio drugi koren.
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 3, 0.10),
            """{ "id": 6, "name": "Drugi koren" }""");

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("korena", exception.Message);
    }

    [Fact]
    public void Read_NonexistentParent_IsRejected()
    {
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 9, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("9", exception.Message);
    }

    [Fact]
    public void Read_Cycle_IsRejected()
    {
        // 3 → roditelj 4, 4 → roditelj 3: ciklus.
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 4, 0.30), LoadNode(4, 3, 0.25), LoadNode(5, 1, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("ciklus", exception.Message);
    }

    [Fact]
    public void Read_NodeNotConnectedToRoot_IsRejected()
    {
        // Čvor 5 nije u ciklusu, ali visi ispod ciklusa 3 ↔ 4, pa do korena ne može da se stigne.
        // (Kada svaki čvor ima najviše jednog roditelja i postoji tačno jedan koren, čvor može
        // biti odvojen od korena samo preko ciklusa — vidi objašnjenje u docs/faze/faza-1.md.)
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 4, 0.30), LoadNode(4, 3, 0.25), LoadNode(5, 3, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("nisu povezani", exception.Message);
        Assert.Contains("5", exception.Message);
    }

    [Fact]
    public void Read_LoadSharesNotSummingToOne_IsRejected()
    {
        // 0,35 + 0,30 + 0,25 + 0,05 = 0,95
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 3, 0.05));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("loadShare", exception.Message);
    }

    [Fact]
    public void Read_LoadOnRoot_IsRejected()
    {
        // Snaga na napojnoj tački je zbir snaga vodova koji izlaze iz korena,
        // pa bi opterećenje u samom korenu bilo izostavljeno iz proračuna.
        string json = Network(
            """{ "id": 0, "name": "Napojna tačka", "loadShare": 0.10 }""",
            MainBusNode,
            LoadNode(2, 1, 0.35), LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25));

        Assert.Throws<InvalidDataException>(() => Read(json));
    }

    [Fact]
    public void Read_NoBatteryNode_IsRejected()
    {
        string json = Network(
            RootNode,
            MainBusNode.Replace("\"hasBattery\": true", "\"hasBattery\": false"),
            LoadNode(2, 1, 0.35), LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 3, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("bateri", exception.Message);
    }

    [Fact]
    public void Read_TwoGeneratorNodes_IsRejected()
    {
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35).Replace("\"powerFactor\": 0.95", "\"powerFactor\": 0.95, \"hasGenerator\": true"),
            LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 3, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("agregat", exception.Message);
    }

    [Fact]
    public void Read_MissingResistance_IsRejected()
    {
        // Zaboravljena otpornost ne sme tiho da postane 0 Ω.
        string json = Network(
            RootNode, MainBusNode,
            LoadNode(2, 1, 0.35).Replace("\"resistanceOhm\": 0.40,", ""),
            LoadNode(3, 1, 0.30), LoadNode(4, 1, 0.25), LoadNode(5, 3, 0.10));

        var exception = Assert.Throws<InvalidDataException>(() => Read(json));
        Assert.Contains("resistanceOhm", exception.Message);
    }

    [Fact]
    public void Read_MalformedJson_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => Read("{ \"rootVoltageKv\": 10.0, \"nodes\": [ "));
    }
}

using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Models;

/// <summary>
/// Testovi mreže napravljene direktno u kodu, bez JSON-a. Tako će je praviti testovi
/// tokova snaga u fazi 2, pa i tada mora da važi ista provera ispravnosti.
/// </summary>
public class NetworkModelTests
{
    private static Node Node(int id, double loadShare = 0, bool battery = false, bool generator = false) =>
        new() { Id = id, Name = $"Čvor {id}", LoadShare = loadShare, PowerFactor = 1.0, HasBattery = battery, HasGenerator = generator };

    private static Branch Line(int from, int to) =>
        new() { FromNodeId = from, ToNodeId = to, ResistanceOhm = 1.0, ReactanceOhm = 2.0 };

    [Fact]
    public void TwoNodeNetwork_FromPlanPhase2_IsValid()
    {
        // Mreža iz testa 1 faze 2: koren 0, vod 0–1 (R = 1 Ω, X = 2 Ω), opterećenje u čvoru 1.
        var network = new NetworkModel(
            rootVoltageKv: 10.0,
            nodes: [Node(0), Node(1, loadShare: 1.0, battery: true, generator: true)],
            branches: [Line(0, 1)]);

        Assert.Equal([1, 0], network.BottomUpOrder.Select(n => n.Id));
    }

    [Fact]
    public void NodeWithTwoParents_IsRejected()
    {
        // U radijalnoj mreži u svaki čvor ulazi tačno jedan vod. Dva voda ka čvoru 2 čine petlju 1–2–3.
        var exception = Assert.Throws<ArgumentException>(() => new NetworkModel(
            rootVoltageKv: 10.0,
            nodes: [Node(0), Node(1, battery: true, generator: true), Node(2, loadShare: 1.0), Node(3)],
            branches: [Line(0, 1), Line(1, 2), Line(1, 3), Line(3, 2)]));

        Assert.Contains("2", exception.Message);
    }

    [Fact]
    public void DuplicateNodeId_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new NetworkModel(
            rootVoltageKv: 10.0,
            nodes: [Node(0), Node(1, loadShare: 1.0, battery: true, generator: true), Node(1)],
            branches: [Line(0, 1)]));
    }

    [Fact]
    public void NegativeResistance_IsRejected()
    {
        var badLine = Line(0, 1) with { ResistanceOhm = -0.1 };

        Assert.Throws<ArgumentException>(() => new NetworkModel(
            rootVoltageKv: 10.0,
            nodes: [Node(0), Node(1, loadShare: 1.0, battery: true, generator: true)],
            branches: [badLine]));
    }

    [Fact]
    public void NonPositiveRootVoltage_IsRejected()
    {
        Assert.Throws<ArgumentException>(() => new NetworkModel(
            rootVoltageKv: 0.0,
            nodes: [Node(0), Node(1, loadShare: 1.0, battery: true, generator: true)],
            branches: [Line(0, 1)]));
    }
}

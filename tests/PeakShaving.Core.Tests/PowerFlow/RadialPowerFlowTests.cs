using PeakShaving.Core.Models;
using PeakShaving.Core.PowerFlow;

namespace PeakShaving.Core.Tests.PowerFlow;

/// <summary>
/// Testovi tokova snaga metodom sumiranja snaga. Prvi test je ručno izračunat primer iz
/// faze 2 u PLAN.md; ostali proveravaju fizičke osobine rezultata (bilans snaga, pad napona,
/// uticaj injekcije baterije).
/// </summary>
public class RadialPowerFlowTests
{
    private static Dictionary<int, NodePower> TwoNodeLoad() => new()
    {
        [1] = new NodePower(ActivePowerKw: 1000.0, ReactivePowerKvar: 500.0),
    };

    [Fact]
    public void TwoNode_HandCalculatedExample_Converges()
    {
        // PLAN.md, faza 2, test 1: U0 = 10 kV, R = 1 Ω, X = 2 Ω, P = 1000 kW, Q = 500 kvar.
        var result = new RadialPowerFlow(TestNetworks.TwoNode()).Solve(TwoNodeLoad());

        Assert.Equal(1013.03, result.RootActivePowerKw, tolerance: 0.01);
        Assert.Equal(526.07, result.RootReactivePowerKvar, tolerance: 0.01);
        Assert.Equal(9.79348, result.NodeVoltagesKv[1], tolerance: 0.00001);
        Assert.InRange(result.Iterations, 1, 5);

        // Napon korena se ne menja — to je napon javne mreže.
        Assert.Equal(10.0, result.NodeVoltagesKv[0]);
    }

    [Fact]
    public void TwoNode_FirstIteration_MatchesTableInPlan()
    {
        // Iteracija 1 (tabela u PLAN.md), naponi su još U0 = 10 kV:
        // ΔP = R·(P² + Q²)/U² = 1 · (1000² + 500²) / 10² = 12 500 W = 12,50 kW
        // ΔQ = X·(P² + Q²)/U² = 2 · 1 250 000 / 100     = 25 000 W  = 25,00 kvar
        // P_početak = 1012,50 kW, Q_početak = 525,00 kvar
        // U1 = U0 − (P_početak·R + Q_početak·X)/U0 = 10 kV − (1012,5 + 1050)/10 V = 10 kV − 206,25 V = 9793,75 V
        var result = new RadialPowerFlow(TestNetworks.TwoNode()).SolveWithFixedIterations(TwoNodeLoad(), iterations: 1);
        var line = result.GetBranchFlow(toNodeId: 1);

        Assert.Equal(12.50, line.ActiveLossKw, precision: 9);
        Assert.Equal(25.00, line.ReactiveLossKvar, precision: 9);
        Assert.Equal(1012.50, line.SendingActivePowerKw, precision: 9);
        Assert.Equal(1000.0, line.ReceivingActivePowerKw, precision: 9);
        Assert.Equal(9.79375, result.NodeVoltagesKv[1], precision: 9);
    }

    [Fact]
    public void TwoNode_SecondIteration_MatchesTableInPlan()
    {
        // Iteracija 2: U1 = 9,79375 kV → ΔP = 1 250 000 / 9,79375² W = 13,03 kW → P_početak = 1013,03 kW;
        // U1 = 10 kV − (1013,03·1 + 526,06·2)/10 V = 9793,48 V.
        var result = new RadialPowerFlow(TestNetworks.TwoNode()).SolveWithFixedIterations(TwoNodeLoad(), iterations: 2);
        var line = result.GetBranchFlow(toNodeId: 1);

        Assert.Equal(13.03, line.ActiveLossKw, tolerance: 0.005);
        Assert.Equal(1013.03, line.SendingActivePowerKw, tolerance: 0.005);
        Assert.Equal(9793.48, result.NodeVoltagesKv[1] * 1000.0, tolerance: 0.005);
    }

    [Fact]
    public void ZeroImpedance_RootPowerEqualsLoads_AndVoltagesEqualRoot()
    {
        // PLAN.md, faza 2, test 2: bez R i X nema gubitaka ni pada napona.
        var network = TestNetworks.Example(withImpedances: false);
        var powers = LoadDistribution.Distribute(network, totalLoadKw: 1000.0);

        var result = new RadialPowerFlow(network).Solve(powers);

        Assert.Equal(powers.Values.Sum(p => p.ActivePowerKw), result.RootActivePowerKw, precision: 9);
        Assert.Equal(powers.Values.Sum(p => p.ReactivePowerKvar), result.RootReactivePowerKvar, precision: 9);
        Assert.Equal(0.0, result.TotalActiveLossKw);
        Assert.All(result.NodeVoltagesKv.Values, voltageKv => Assert.Equal(10.0, voltageKv));
    }

    [Fact]
    public void ExampleNetwork_PowerBalance_RootEqualsLoadsPlusLosses()
    {
        // PLAN.md, faza 2, test 3: sva snaga uzeta iz mreže ili se potroši, ili izgubi u vodovima.
        var network = TestNetworks.Example();
        var powers = LoadDistribution.Distribute(network, totalLoadKw: 1500.0);

        var result = new RadialPowerFlow(network).Solve(powers);

        double loadsKw = powers.Values.Sum(p => p.ActivePowerKw);
        double lossesKw = result.BranchFlows.Sum(b => b.ActiveLossKw);
        Assert.Equal(loadsKw + lossesKw, result.RootActivePowerKw, tolerance: 1e-6);
        Assert.Equal(lossesKw, result.TotalActiveLossKw, tolerance: 1e-9);
        Assert.True(lossesKw > 0);
    }

    [Fact]
    public void BatteryInjection_ReducesRootPowerAndLossOnMainLine()
    {
        // PLAN.md, faza 2, test 4: baterija u čvoru 1 ulazi kao negativno opterećenje.
        var network = TestNetworks.Example();
        var withoutBattery = LoadDistribution.Distribute(network, totalLoadKw: 1500.0);
        var withBattery = new Dictionary<int, NodePower>(withoutBattery)
        {
            [1] = new NodePower(ActivePowerKw: -300.0, ReactivePowerKvar: 0.0),
        };

        var flow = new RadialPowerFlow(network);
        var before = flow.Solve(withoutBattery);
        var after = flow.Solve(withBattery);

        Assert.True(after.RootActivePowerKw < before.RootActivePowerKw);
        Assert.True(after.GetBranchFlow(toNodeId: 1).ActiveLossKw < before.GetBranchFlow(toNodeId: 1).ActiveLossKw);

        // Baterija ne smanjuje snagu na korenu za tačno 300 kW, nego za malo više:
        // manja struja kroz vod 0–1 znači i manje gubitke na njemu.
        double reductionKw = before.RootActivePowerKw - after.RootActivePowerKw;
        Assert.True(reductionKw > 300.0);
    }

    [Fact]
    public void ExampleNetwork_WithoutInjection_AllVoltagesBelowRoot()
    {
        // PLAN.md, faza 2, test 5: svaki napon je manji od U0 kada snaga teče samo od korena ka potrošačima.
        var network = TestNetworks.Example();
        var result = new RadialPowerFlow(network).Solve(LoadDistribution.Distribute(network, totalLoadKw: 1500.0));

        foreach (var node in network.Nodes.Where(n => n.Id != network.Root.Id))
            Assert.True(result.NodeVoltagesKv[node.Id] < 10.0, $"Napon čvora {node.Id} nije manji od U0.");

        // Čvor 5 je najdalje od korena (vodovi 0–1, 1–3, 3–5), pa ima najniži napon.
        Assert.Equal(5, result.NodeVoltagesKv.MinBy(pair => pair.Value).Key);
    }

    [Fact]
    public void TooLargeLoad_ThrowsWithClearMessage()
    {
        // 100 000 kW na vodu R = 1 Ω, X = 2 Ω: već u prvoj iteraciji pad napona je
        // (100 000·1 + 50 000·2)/10 V = 20 kV, veći od U0 = 10 kV. Rešenje ne postoji.
        var load = new Dictionary<int, NodePower> { [1] = new NodePower(100_000.0, 50_000.0) };

        var exception = Assert.Throws<InvalidOperationException>(
            () => new RadialPowerFlow(TestNetworks.TwoNode()).Solve(load));
        Assert.Contains("napon", exception.Message);
    }

    [Fact]
    public void PowerAtRoot_IsRejected()
    {
        // Snaga na napojnoj tački je zbir tokova vodova iz korena; snaga zadata u korenu ne bi ušla u proračun.
        var powers = new Dictionary<int, NodePower> { [0] = new NodePower(100.0, 0.0), [1] = new NodePower(1000.0, 500.0) };

        Assert.Throws<ArgumentException>(() => new RadialPowerFlow(TestNetworks.TwoNode()).Solve(powers));
    }

    [Fact]
    public void UnknownNode_IsRejected()
    {
        var powers = new Dictionary<int, NodePower> { [7] = new NodePower(100.0, 0.0) };

        Assert.Throws<ArgumentException>(() => new RadialPowerFlow(TestNetworks.TwoNode()).Solve(powers));
    }
}

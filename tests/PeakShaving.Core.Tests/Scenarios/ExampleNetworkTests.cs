using PeakShaving.Core.PowerFlow;

namespace PeakShaving.Core.Tests.Scenarios;

/// <summary>
/// Provera da primer mreže iz data/network.json ima tražene osobine:
/// pri vršnom opterećenju gubici reda 1–3 % i pad napona do oko 5 %.
/// </summary>
public class ExampleNetworkTests
{
    // Vršno opterećenje u scenarijima je oko 1500 kW (dan sa dugim vrhom).
    private const double PeakLoadKw = 1500;

    [Fact]
    public void Network_HasExpectedTopology()
    {
        var network = DataFiles.Network();

        Assert.Equal(6, network.Nodes.Count);
        Assert.Equal(1, network.Nodes.Single(n => n.HasBattery).Id);
        Assert.Equal(1, network.Nodes.Single(n => n.HasGenerator).Id);
        Assert.Equal(3, network.GetBranchToParent(5)!.FromNodeId);
    }

    [Fact]
    public void AtPeakLoad_LossesAreBetween1And3Percent()
    {
        var network = DataFiles.Network();

        var result = new RadialPowerFlow(network).Solve(LoadDistribution.Distribute(network, PeakLoadKw));

        double lossPercent = result.TotalActiveLossKw / PeakLoadKw * 100;
        Assert.InRange(lossPercent, 1.0, 3.0);
    }

    [Fact]
    public void AtPeakLoad_VoltageDropIsVisibleButAtMost5Percent()
    {
        var network = DataFiles.Network();

        var result = new RadialPowerFlow(network).Solve(LoadDistribution.Distribute(network, PeakLoadKw));

        // Pad napona [%] = (U0 − U_min) / U0 · 100
        double minVoltageKv = result.NodeVoltagesKv.Values.Min();
        double dropPercent = (network.RootVoltageKv - minVoltageKv) / network.RootVoltageKv * 100;
        Assert.InRange(dropPercent, 2.0, 5.0);

        // Najdalji čvor (pomoćna potrošnja, iza hale B) ima najniži napon.
        Assert.Equal(minVoltageKv, result.NodeVoltagesKv[5]);
    }
}

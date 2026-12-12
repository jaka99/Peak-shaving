using PeakShaving.Core.PowerFlow;

namespace PeakShaving.Core.Tests.PowerFlow;

/// <summary>
/// Testovi raspodele ukupnog opterećenja iz profila po čvorovima mreže:
/// P_i = loadShare_i · P_ukupno, Q_i = P_i · tan φ_i.
/// </summary>
public class LoadDistributionTests
{
    [Fact]
    public void Distribute_ExampleNetwork_SplitsByLoadShare()
    {
        var powers = LoadDistribution.Distribute(TestNetworks.Example(), totalLoadKw: 1000.0);

        // Hala A: P = 0,35 · 1000 = 350 kW; cos φ = 0,95 → tan φ = 0,328684 → Q = 115,04 kvar
        Assert.Equal(350.0, powers[2].ActivePowerKw, precision: 9);
        Assert.Equal(115.039, powers[2].ReactivePowerKvar, precision: 3);

        // Rashladni sistem: P = 250 kW; cos φ = 0,85 → tan φ = √(1 − 0,7225) / 0,85 = 0,619744 → Q = 154,94 kvar
        Assert.Equal(250.0, powers[4].ActivePowerKw, precision: 9);
        Assert.Equal(154.936, powers[4].ReactivePowerKvar, precision: 3);

        // Koren i glavna sabirnica nemaju opterećenje.
        Assert.Equal(0.0, powers[0].ActivePowerKw);
        Assert.Equal(0.0, powers[1].ActivePowerKw);

        // Zbir svih P je ukupno opterećenje.
        Assert.Equal(1000.0, powers.Values.Sum(p => p.ActivePowerKw), precision: 9);
    }
}

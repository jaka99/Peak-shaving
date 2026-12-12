using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Models;

/// <summary>
/// Testovi klase Node: proverava se faktor kojim se iz aktivne snage opterećenja
/// dobija reaktivna snaga (Q = P · tan φ), sa vrednostima izračunatim ručno.
/// </summary>
public class NodeTests
{
    [Fact]
    public void ReactivePowerFactor_PowerFactor095_MatchesHandCalculation()
    {
        // cos φ = 0,95  →  sin φ = √(1 − 0,95²) = √0,0975 = 0,312250
        // tan φ = sin φ / cos φ = 0,312250 / 0,95 = 0,328684
        var node = new Node { Id = 2, Name = "Serverska hala A", LoadShare = 0.35, PowerFactor = 0.95 };

        Assert.Equal(0.328684, node.ReactivePowerFactor, precision: 6);
    }

    [Fact]
    public void ReactivePowerFactor_PowerFactor1_IsZero()
    {
        // cos φ = 1 znači čisto aktivno opterećenje: φ = 0, tan φ = 0, pa je Q = 0.
        var node = new Node { Id = 1, Name = "Glavna sabirnica", PowerFactor = 1.0 };

        Assert.Equal(0.0, node.ReactivePowerFactor, precision: 12);
    }

    [Fact]
    public void ReactivePowerFactor_GivesReactivePowerForLoad()
    {
        // P = 1000 kW, cos φ = 0,8  →  tan φ = 0,6 / 0,8 = 0,75  →  Q = 750 kvar
        var node = new Node { Id = 3, Name = "Rashladni sistem", PowerFactor = 0.8 };

        double reactivePowerKvar = 1000.0 * node.ReactivePowerFactor;

        Assert.Equal(750.0, reactivePowerKvar, precision: 9);
    }
}

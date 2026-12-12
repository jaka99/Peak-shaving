using PeakShaving.Core;

namespace PeakShaving.Core.Tests;

/// <summary>
/// Probni testovi iz faze 0. Njihova glavna svrha je da potvrde da testni projekat
/// vidi biblioteku PeakShaving.Core i da xUnit radi. Usput proveravaju preračunavanje
/// jedinica koje će trebati tokovima snaga u fazi 2.
/// </summary>
public class UnitConversionTests
{
    [Fact]
    public void WattsToKilowatts_LossFromPlanExample_Gives12Point5Kw()
    {
        // Primer 1 iz faze 2 u PLAN.md, prva iteracija:
        // ΔP = R · (P² + Q²) / U² = 1 Ω · (1000² + 500²) / 10² = 12 500 W
        // R [Ω], P [kW], Q [kvar], U [kV] → rezultat je u W, pa očekujemo 12,5 kW.
        double lossW = 1.0 * (1000.0 * 1000.0 + 500.0 * 500.0) / (10.0 * 10.0);

        double lossKw = UnitConversion.WattsToKilowatts(lossW);

        Assert.Equal(12.5, lossKw, precision: 10);
    }

    [Fact]
    public void VoltsToKilovolts_VoltageDrop_IsDividedBy1000()
    {
        // Pad napona iz istog primera, prva iteracija:
        // ΔU = (P · R + Q · X) / U = (1000 · 1 + 500 · 2) / 10 = 200 V = 0,2 kV
        double dropV = (1000.0 * 1.0 + 500.0 * 2.0) / 10.0;

        double dropKv = UnitConversion.VoltsToKilovolts(dropV);

        Assert.Equal(0.2, dropKv, precision: 10);
    }
}

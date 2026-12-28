using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Models;

/// <summary>
/// Testovi preračunavanja stanja napunjenosti (SoC %) u energiju (kWh) i nazad,
/// koje koristi prozor jer korisnik granice baterije zadaje u procentima.
/// </summary>
public class StateOfChargeTests
{
    [Theory]
    [InlineData(10, 500, 50)]      // 10 % od 500 kWh = 50 kWh
    [InlineData(95, 500, 475)]     // 95 % od 500 kWh = 475 kWh
    [InlineData(0, 200, 0)]
    [InlineData(100, 200, 200)]
    public void ToEnergyKwh_IsPercentOfCapacity(double socPercent, double capacityKwh, double expectedKwh)
    {
        Assert.Equal(expectedKwh, StateOfCharge.ToEnergyKwh(socPercent, capacityKwh), precision: 9);
    }

    [Fact]
    public void ToPercent_IsInverseOfToEnergy()
    {
        // 271,84 kWh od 500 kWh = 54,368 %
        Assert.Equal(54.368, StateOfCharge.ToPercent(271.84, 500), precision: 9);
        Assert.Equal(37.5, StateOfCharge.ToPercent(StateOfCharge.ToEnergyKwh(37.5, 320), 320), precision: 9);
    }
}

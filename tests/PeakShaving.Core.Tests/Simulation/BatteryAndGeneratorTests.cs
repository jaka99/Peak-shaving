using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;

namespace PeakShaving.Core.Tests.Simulation;

/// <summary>
/// Testovi baterije i agregata. Parametri baterije su iz ručnog primera faze 3 u PLAN.md
/// (C = 200 kWh, E_min = 40, E_max = 200, P_max = 100 kW, η = 0,95), a korak je Δt = 0,25 h.
/// </summary>
public class BatteryAndGeneratorTests
{
    private const double TimeStepHours = 0.25;

    private static Battery CreateBattery(double initialEnergyKwh) => new(new BatteryParameters
    {
        CapacityKwh = 200,
        MinEnergyKwh = 40,
        MaxEnergyKwh = 200,
        MaxChargePowerKw = 100,
        MaxDischargePowerKw = 100,
        ChargeEfficiency = 0.95,
        DischargeEfficiency = 0.95,
        InitialEnergyKwh = initialEnergyKwh,
    });

    [Fact]
    public void NewBattery_StartsWithInitialEnergy_AndShowsStateOfCharge()
    {
        var battery = CreateBattery(initialEnergyKwh: 120);

        Assert.Equal(120.0, battery.EnergyKwh);
        // SoC = E / C · 100 = 120 / 200 · 100 = 60 %
        Assert.Equal(60.0, battery.StateOfChargePercent, precision: 12);
    }

    [Fact]
    public void MaxDischarge_WithEnoughEnergy_IsLimitedByPower()
    {
        // (E − E_min) · η_dis / Δt = (120 − 40) · 0,95 / 0,25 = 304 kW > P_dis_max = 100 kW
        var battery = CreateBattery(initialEnergyKwh: 120);

        Assert.Equal(100.0, battery.GetMaxDischargePowerKw(TimeStepHours), precision: 12);
    }

    [Fact]
    public void MaxDischarge_NearlyEmpty_IsLimitedByEnergy()
    {
        // (E − E_min) · η_dis / Δt = (50 − 40) · 0,95 / 0,25 = 38 kW < P_dis_max = 100 kW
        var battery = CreateBattery(initialEnergyKwh: 50);

        Assert.Equal(38.0, battery.GetMaxDischargePowerKw(TimeStepHours), precision: 9);
    }

    [Fact]
    public void MaxCharge_NearlyFull_IsLimitedByEnergy()
    {
        // (E_max − E) / (η_chg · Δt) = (200 − 190) / (0,95 · 0,25) = 10 / 0,2375 = 42,105263 kW
        var battery = CreateBattery(initialEnergyKwh: 190);

        Assert.Equal(42.105263, battery.GetMaxChargePowerKw(TimeStepHours), precision: 6);
    }

    [Fact]
    public void Discharge_ReducesEnergyByLossesIncluded()
    {
        // E -= P · Δt / η_dis = 100 · 0,25 / 0,95 = 26,315789 kWh  →  E = 120 − 26,315789 = 93,684211 kWh
        // Iz baterije izađe više energije (26,32 kWh) nego što stigne u mrežu (25 kWh).
        var battery = CreateBattery(initialEnergyKwh: 120);

        battery.Discharge(100, TimeStepHours);

        Assert.Equal(93.684211, battery.EnergyKwh, precision: 6);
    }

    [Fact]
    public void Charge_IncreasesEnergyByLessThanTakenFromGrid()
    {
        // E += P · Δt · η_chg = 100 · 0,25 · 0,95 = 23,75 kWh  →  E = 120 + 23,75 = 143,75 kWh
        var battery = CreateBattery(initialEnergyKwh: 120);

        battery.Charge(100, TimeStepHours);

        Assert.Equal(143.75, battery.EnergyKwh, precision: 9);
    }

    [Fact]
    public void Discharge_AtEnergyLimit_EndsExactlyAtMinimum()
    {
        // Pražnjenje sa 38 kW iz 50 kWh: 50 − 38 · 0,25 / 0,95 = 50 − 10 = 40 kWh = E_min.
        // Računar može dobiti 39,99999999999999; baterija to mora vratiti tačno na E_min.
        var battery = CreateBattery(initialEnergyKwh: 50);

        battery.Discharge(battery.GetMaxDischargePowerKw(TimeStepHours), TimeStepHours);

        Assert.Equal(40.0, battery.EnergyKwh);
        Assert.Equal(0.0, battery.GetMaxDischargePowerKw(TimeStepHours));
    }

    [Fact]
    public void Discharge_MoreThanAllowed_IsRejected()
    {
        var battery = CreateBattery(initialEnergyKwh: 50);

        Assert.Throws<ArgumentOutOfRangeException>(() => battery.Discharge(50, TimeStepHours));
        Assert.Equal(50.0, battery.EnergyKwh);   // neuspelo pražnjenje ne menja stanje
    }

    [Fact]
    public void Charge_MoreThanAllowed_IsRejected()
    {
        var battery = CreateBattery(initialEnergyKwh: 190);

        Assert.Throws<ArgumentOutOfRangeException>(() => battery.Charge(100, TimeStepHours));
    }

    [Theory]
    [InlineData(200.0, 200.0)]   // traženo manje od nominalne snage
    [InlineData(300.0, 250.0)]   // ograničeno nominalnom snagom 250 kW
    [InlineData(-10.0, 0.0)]     // agregat ne troši snagu
    public void Generator_Dispatch_IsLimitedToNominalPower(double requestedKw, double expectedKw)
    {
        var generator = new Generator(new GeneratorParameters { NominalPowerKw = 250 });

        Assert.Equal(expectedKw, generator.Dispatch(requestedKw));
    }
}

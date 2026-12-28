using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Models;

/// <summary>
/// Testovi provere ulaznih parametara (baterija, agregat, cene, simulacija).
/// Ispravni parametri su oni iz ručnog primera simulacije; svaki test
/// pokvari tačno jednu vrednost i očekuje da Validate() to prijavi.
/// </summary>
public class ParametersTests
{
    // Parametri baterije iz ručnog primera simulacije.
    private static BatteryParameters ValidBattery() => new()
    {
        CapacityKwh = 200,
        MinEnergyKwh = 40,
        MaxEnergyKwh = 200,
        MaxChargePowerKw = 100,
        MaxDischargePowerKw = 100,
        ChargeEfficiency = 0.95,
        DischargeEfficiency = 0.95,
        InitialEnergyKwh = 120,
    };

    private static PriceParameters ValidPrices() => new()
    {
        DemandPriceRsdPerKwMonth = 1000,
        EnergyPriceRsdPerKwh = 15,
        GeneratorPriceRsdPerKwh = 40,
    };

    [Fact]
    public void Battery_ValidParameters_PassValidation()
    {
        var exception = Record.Exception(() => ValidBattery().Validate());

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(200, 200)]  // E_min = E_max
    [InlineData(150, 100)]  // E_min > E_max
    public void Battery_MinEnergyNotBelowMax_IsRejected(double minKwh, double maxKwh)
    {
        var battery = ValidBattery() with { MinEnergyKwh = minKwh, MaxEnergyKwh = maxKwh, InitialEnergyKwh = minKwh };

        Assert.Throws<ArgumentException>(() => battery.Validate());
    }

    [Fact]
    public void Battery_MaxEnergyAboveCapacity_IsRejected()
    {
        var battery = ValidBattery() with { MaxEnergyKwh = 250 };

        Assert.Throws<ArgumentException>(() => battery.Validate());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    [InlineData(1.05)]
    public void Battery_EfficiencyOutsideZeroToOne_IsRejected(double efficiency)
    {
        Assert.Throws<ArgumentException>(() => (ValidBattery() with { ChargeEfficiency = efficiency }).Validate());
        Assert.Throws<ArgumentException>(() => (ValidBattery() with { DischargeEfficiency = efficiency }).Validate());
    }

    [Theory]
    [InlineData(30)]   // ispod E_min = 40
    [InlineData(210)]  // iznad E_max = 200
    public void Battery_InitialEnergyOutsideLimits_IsRejected(double initialKwh)
    {
        var battery = ValidBattery() with { InitialEnergyKwh = initialKwh };

        Assert.Throws<ArgumentException>(() => battery.Validate());
    }

    [Fact]
    public void Battery_NegativeDischargePower_IsRejected()
    {
        var battery = ValidBattery() with { MaxDischargePowerKw = -1 };

        Assert.Throws<ArgumentException>(() => battery.Validate());
    }

    [Fact]
    public void Generator_NegativeNominalPower_IsRejected()
    {
        var generator = new GeneratorParameters { NominalPowerKw = -10 };

        Assert.Throws<ArgumentException>(() => generator.Validate());
    }

    [Fact]
    public void Prices_TariffWithWrongNumberOfHours_IsRejected()
    {
        var prices = ValidPrices() with { HourlyEnergyPricesRsdPerKwh = new double[23] };

        Assert.Throws<ArgumentException>(() => prices.Validate());
    }

    [Fact]
    public void Prices_WithoutTariff_UseSinglePrice()
    {
        var prices = ValidPrices();

        Assert.Equal(15.0, prices.GetEnergyPriceRsdPerKwh(new DateTime(2026, 1, 1, 14, 30, 0)));
    }

    [Fact]
    public void Prices_WithTariff_UsePriceForHourOfTimestamp()
    {
        // Tarifa: noću (0–6 h) 8 din/kWh, ostatak dana 18 din/kWh.
        double[] tariff = Enumerable.Range(0, 24).Select(hour => hour < 7 ? 8.0 : 18.0).ToArray();
        var prices = ValidPrices() with { HourlyEnergyPricesRsdPerKwh = tariff };

        Assert.Equal(8.0, prices.GetEnergyPriceRsdPerKwh(new DateTime(2026, 1, 1, 6, 45, 0)));
        Assert.Equal(18.0, prices.GetEnergyPriceRsdPerKwh(new DateTime(2026, 1, 1, 7, 0, 0)));
    }

    [Fact]
    public void Simulation_NonPositiveGridLimit_IsRejected()
    {
        var parameters = new SimulationParameters
        {
            GridLimitKw = 0,
            Battery = ValidBattery(),
            Generator = new GeneratorParameters { NominalPowerKw = 250 },
            Prices = ValidPrices(),
        };

        Assert.Throws<ArgumentException>(() => parameters.Validate());
    }

    [Fact]
    public void Simulation_InvalidBattery_IsRejected()
    {
        // SimulationParameters.Validate() mora da proveri i sve svoje delove.
        var parameters = new SimulationParameters
        {
            GridLimitKw = 1100,
            Battery = ValidBattery() with { MinEnergyKwh = 250 },
            Generator = new GeneratorParameters { NominalPowerKw = 250 },
            Prices = ValidPrices(),
        };

        Assert.Throws<ArgumentException>(() => parameters.Validate());
    }
}

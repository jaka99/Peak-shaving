using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Economics;

/// <summary>
/// Zajednički podaci za testove obračuna: parametri i cene iz faza 3 i 4 u PLAN.md
/// i pravljenje profila sa zadatim korakom.
/// </summary>
internal static class EconomicsTestData
{
    public static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0);

    // Parametri iz faze 3 u PLAN.md, cene iz faze 4: snaga 1000 din/kW, energija 15 din/kWh, agregat 40 din/kWh.
    public static SimulationParameters PlanParameters(IReadOnlyList<double>? tariff = null) => new()
    {
        GridLimitKw = 1100,
        Battery = new BatteryParameters
        {
            CapacityKwh = 200,
            MinEnergyKwh = 40,
            MaxEnergyKwh = 200,
            MaxChargePowerKw = 100,
            MaxDischargePowerKw = 100,
            ChargeEfficiency = 0.95,
            DischargeEfficiency = 0.95,
            InitialEnergyKwh = 120,
        },
        Generator = new GeneratorParameters { NominalPowerKw = 250 },
        Prices = new PriceParameters
        {
            DemandPriceRsdPerKwMonth = 1000,
            EnergyPriceRsdPerKwh = 15,
            GeneratorPriceRsdPerKwh = 40,
            HourlyEnergyPricesRsdPerKwh = tariff,
        },
    };

    public static LoadProfile Profile(DateTime start, int stepMinutes, params double[] loadsKw) =>
        new(loadsKw.Select((loadKw, i) => new LoadSample(start.AddMinutes(stepMinutes * i), loadKw)));

    /// <summary>Profil sa korakom od 15 min, od 1. 1. 2026. u ponoć.</summary>
    public static LoadProfile QuarterHourProfile(params double[] loadsKw) => Profile(Start, 15, loadsKw);
}

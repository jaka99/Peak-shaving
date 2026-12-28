using PeakShaving.Core.Models;

namespace PeakShaving.Core.Simulation;

/// <summary>
/// Pokreće simulaciju nad celim profilom opterećenja: u svakom koraku kontroler odlučuje o bateriji
/// i agregatu, a rezultat koraka se pamti. Baterija počinje sa zadatom početnom energijom i njeno
/// stanje se prenosi iz koraka u korak. Poziva ga ViewModel (preko SimulationComparison).
/// </summary>
public static class Simulator
{
    /// <exception cref="ArgumentException">Parametri nisu ispravni.</exception>
    /// <exception cref="InvalidOperationException">Tokovi snaga ili korekcija kontrolera nisu konvergirali.</exception>
    public static SimulationResult Run(LoadProfile profile, NetworkModel network, SimulationParameters parameters)
    {
        parameters.Validate();

        // Nova baterija za svako pokretanje, da bi svaka simulacija krenula od iste početne energije.
        var battery = new Battery(parameters.Battery);
        var generator = new Generator(parameters.Generator);
        var controller = new PeakShavingController(network, parameters.GridLimitKw, battery, generator);

        var steps = new List<SimulationStep>(profile.Samples.Count);
        foreach (var sample in profile.Samples)
        {
            var decision = controller.ExecuteStep(sample.LoadKw, profile.TimeStepHours);

            steps.Add(new SimulationStep
            {
                Timestamp = sample.Timestamp,
                LoadKw = sample.LoadKw,
                GridPowerWithoutControlKw = decision.GridPowerWithoutControlKw,
                GridPowerKw = decision.PowerFlow.RootActivePowerKw,
                DischargePowerKw = decision.DischargePowerKw,
                ChargePowerKw = decision.ChargePowerKw,
                GeneratorPowerKw = decision.GeneratorPowerKw,
                BatteryEnergyKwh = battery.EnergyKwh,
                LineLossKw = decision.PowerFlow.TotalActiveLossKw,
                UncoveredExcessKw = decision.UncoveredExcessKw,
                NodeVoltagesKv = decision.PowerFlow.NodeVoltagesKv,
            });
        }

        return new SimulationResult
        {
            Steps = steps,
            Parameters = parameters,
            TimeStepHours = profile.TimeStepHours,
        };
    }

    /// <summary>
    /// Referentni slučaj „bez upravljanja": ista simulacija, ali baterija ne može ni da se puni ni da
    /// se prazni, a agregat ima snagu 0. Snaga iz mreže je tada opterećenje plus gubici u vodovima.
    /// </summary>
    /// <exception cref="ArgumentException">Parametri nisu ispravni.</exception>
    public static SimulationResult RunWithoutControl(LoadProfile profile, NetworkModel network, SimulationParameters parameters)
    {
        // Koristi se isti kontroler i isti proračun tokova snaga kao sa upravljanjem, samo sa nultim
        // snagama baterije i agregata. Tako se dve simulacije razlikuju jedino po upravljanju,
        // pa je poređenje pošteno. Kontroler tada svako prekoračenje beleži kao nepokriveno.
        var withoutControl = parameters with
        {
            Battery = parameters.Battery with { MaxChargePowerKw = 0, MaxDischargePowerKw = 0 },
            Generator = parameters.Generator with { NominalPowerKw = 0 },
        };
        return Run(profile, network, withoutControl);
    }
}

using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;

namespace PeakShaving.Core.Economics;

/// <summary>
/// Od dve simulacije nad istim profilom — bez upravljanja i sa upravljanjem — pravi sve pokazatelje
/// iz specifikacije: obračunsku snagu, energije, broj i trajanje prekoračenja, nepokrivena prekoračenja,
/// rad baterije i agregata, gubitke, neto uštedu i stanje baterije na početku svakog prekoračenja.
/// U fazi 6 ga poziva ViewModel posle pokretanja simulacije.
/// </summary>
public static class SummaryCalculator
{
    /// <exception cref="ArgumentException">Simulacije nisu urađene nad istim profilom.</exception>
    public static SimulationSummary Create(SimulationResult withoutControl, SimulationResult withControl)
    {
        EnsureSameProfile(withoutControl, withControl);
        double limitKw = withControl.Parameters.GridLimitKw;

        var exceedances = FindExceedances(withControl, limitKw);

        // Bez upravljanja ništa ne pokriva prekoračenje: svaki korak iznad granice je prekoračenje
        // i svako prekoračenje je nepokriveno.
        var withoutRuns = FindRuns(withoutControl.Steps, step => step.GridPowerKw > limitKw);

        // Sa upravljanjem kontroler drži snagu na granici sa tolerancijom 0,01 kW, pa se prekoračenjem
        // smatra samo ono što je ostalo iznad toga.
        var withRuns = FindRuns(withControl.Steps,
            step => step.GridPowerKw > limitKw + PeakShavingController.PowerToleranceKw);

        return new SimulationSummary
        {
            WithoutControl = CreateIndicators(withoutControl, withoutRuns, uncoveredCount: withoutRuns.Count),
            WithControl = CreateIndicators(withControl, withRuns, uncoveredCount: exceedances.Count(e => !e.IsCovered)),
            Savings = SavingsCalculator.Calculate(withoutControl, withControl),
            Exceedances = exceedances,
        };
    }

    internal static void EnsureSameProfile(SimulationResult withoutControl, SimulationResult withControl)
    {
        bool same = withoutControl.Steps.Count == withControl.Steps.Count
            && withoutControl.Steps.Zip(withControl.Steps).All(pair => pair.First.Timestamp == pair.Second.Timestamp);
        if (!same)
            throw new ArgumentException("Simulacije bez upravljanja i sa upravljanjem moraju biti urađene nad istim profilom.");
    }

    private static ScenarioIndicators CreateIndicators(SimulationResult result, List<(int Start, int Count)> exceedanceRuns, int uncoveredCount)
    {
        double dt = result.TimeStepHours;
        var battery = result.Parameters.Battery;

        // Energija iz baterije i u bateriju, gledano sa strane mreže: E = Σ P · Δt   [kWh]
        double dischargedKwh = result.Steps.Sum(s => s.DischargePowerKw * dt);
        double chargedKwh = result.Steps.Sum(s => s.ChargePowerKw * dt);

        // Gubici u bateriji [kWh]:
        // pri punjenju od uzetog iz mreže u bateriju ne uđe deo (1 − η_chg),
        // pri pražnjenju iz baterije izađe 1/η_dis puta više nego što stigne u mrežu.
        // Ovo je samo za prikaz — ti gubici su već sadržani u energiji iz mreže.
        double batteryLossKwh = chargedKwh * (1 - battery.ChargeEfficiency)
                              + dischargedKwh * (1 / battery.DischargeEfficiency - 1);

        return new ScenarioIndicators
        {
            BillingDemandKw = DemandCalculator.GetBillingDemandKw(result),
            GridEnergyKwh = SavingsCalculator.GetGridEnergyKwh(result),
            EnergyCostRsd = SavingsCalculator.GetEnergyCostRsd(result),
            ExceedanceCount = exceedanceRuns.Count,
            ExceedanceDurationHours = exceedanceRuns.Sum(run => run.Count) * dt,
            UncoveredExceedanceCount = uncoveredCount,
            BatteryDischargedEnergyKwh = dischargedKwh,
            BatteryChargedEnergyKwh = chargedKwh,
            BatteryLossKwh = batteryLossKwh,
            GeneratorEnergyKwh = SavingsCalculator.GetGeneratorEnergyKwh(result),
            // Uzastopni koraci rada agregata su jedno angažovanje.
            GeneratorStartCount = FindRuns(result.Steps, s => s.GeneratorPowerKw > 0).Count,
            // Gubici energije u vodovima: E = Σ ΔP_k · Δt   [kWh]
            LineLossKwh = result.Steps.Sum(s => s.LineLossKw * dt),
        };
    }

    // Prekoračenje = niz uzastopnih koraka u kojima bi snaga bez upravljanja bila iznad granice.
    private static List<ExceedanceEvent> FindExceedances(SimulationResult withControl, double limitKw)
    {
        var steps = withControl.Steps;
        var battery = withControl.Parameters.Battery;

        return FindRuns(steps, step => step.GridPowerWithoutControlKw > limitKw)
            .Select(run =>
            {
                var runSteps = steps.Skip(run.Start).Take(run.Count).ToList();

                // Stanje baterije na početku prekoračenja = energija na kraju prethodnog koraka,
                // odnosno početna energija ako prekoračenje počinje u prvom koraku.
                double energyAtStartKwh = run.Start == 0 ? battery.InitialEnergyKwh : steps[run.Start - 1].BatteryEnergyKwh;

                return new ExceedanceEvent
                {
                    Start = runSteps[0].Timestamp,
                    StepCount = run.Count,
                    DurationHours = run.Count * withControl.TimeStepHours,
                    MaxExcessKw = runSteps.Max(s => s.GridPowerWithoutControlKw) - limitKw,
                    BatteryEnergyAtStartKwh = energyAtStartKwh,
                    // SoC = E / C · 100   [%], samo za prikaz
                    BatteryStateOfChargeAtStartPercent = energyAtStartKwh / battery.CapacityKwh * 100.0,
                    IsCovered = runSteps.All(s => s.UncoveredExcessKw == 0),
                };
            })
            .ToList();
    }

    // Nalazi nizove uzastopnih koraka koji ispunjavaju uslov: (indeks prvog koraka, broj koraka).
    private static List<(int Start, int Count)> FindRuns(IReadOnlyList<SimulationStep> steps, Func<SimulationStep, bool> condition)
    {
        var runs = new List<(int Start, int Count)>();
        int? runStart = null;

        for (int i = 0; i <= steps.Count; i++)
        {
            // i == steps.Count je „korak posle poslednjeg", da bi se zatvorio niz koji traje do kraja profila.
            bool inRun = i < steps.Count && condition(steps[i]);
            if (inRun && runStart is null)
                runStart = i;
            else if (!inRun && runStart is { } start)
            {
                runs.Add((start, i - start));
                runStart = null;
            }
        }
        return runs;
    }
}

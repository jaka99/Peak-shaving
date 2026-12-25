using System.Globalization;
using PeakShaving.Core.Models;
using PeakShaving.Core.PowerFlow;

namespace PeakShaving.Core.Simulation;

/// <summary>
/// Kontroler sa pravilom praga (bez predikcije): u svakom koraku odlučuje o pražnjenju ili punjenju
/// baterije i o angažovanju agregata, tako da snaga na napojnoj tački ne pređe zadatu granicu.
/// Snagu na korenu meri proračunom tokova snaga, a potrebnu snagu koriguje iterativno, jer baterija
/// i agregat menjaju i gubitke u mreži. Koristi ga Simulator, jednom za svaki korak profila.
/// </summary>
public sealed class PeakShavingController
{
    /// <summary>Korekcija je gotova kada je snaga na korenu na ovoliko kW od granice.</summary>
    public const double PowerToleranceKw = 0.01;

    /// <summary>Najviše ponavljanja korekcije u jednom koraku.</summary>
    public const int MaxCorrectionIterations = 10;

    private readonly NetworkModel _network;
    private readonly RadialPowerFlow _powerFlow;
    private readonly Battery _battery;
    private readonly Generator _generator;
    private readonly double _gridLimitKw;
    private readonly int _batteryNodeId;
    private readonly int _generatorNodeId;

    public PeakShavingController(NetworkModel network, double gridLimitKw, Battery battery, Generator generator)
    {
        _network = network;
        _powerFlow = new RadialPowerFlow(network);
        _gridLimitKw = gridLimitKw;
        _battery = battery;
        _generator = generator;

        // Čvorovi se čitaju iz mreže; NetworkModel garantuje da postoji tačno jedan svake vrste.
        _batteryNodeId = network.Nodes.Single(n => n.HasBattery).Id;
        _generatorNodeId = network.Nodes.Single(n => n.HasGenerator).Id;
    }

    /// <summary>
    /// Donosi odluku za jedan korak i odmah menja energiju baterije.
    /// </summary>
    /// <param name="totalLoadKw">Ukupno opterećenje data centra u ovom koraku [kW].</param>
    /// <param name="timeStepHours">Trajanje koraka Δt [h].</param>
    /// <exception cref="InvalidOperationException">Iterativna korekcija nije konvergirala.</exception>
    public ControlDecision ExecuteStep(double totalLoadKw, double timeStepHours)
    {
        var loads = LoadDistribution.Distribute(_network, totalLoadKw);
        var flowWithoutControl = _powerFlow.Solve(loads);
        double gridPowerWithoutControlKw = flowWithoutControl.RootActivePowerKw;

        // Prvo se proverava prekoračenje; samo ako ga nema, baterija sme da se puni.
        // Tako u jednom koraku nikad nema i punjenja i pražnjenja.
        return gridPowerWithoutControlKw > _gridLimitKw
            ? CoverExceedance(loads, flowWithoutControl, timeStepHours)
            : ChargeIfPossible(loads, flowWithoutControl, timeStepHours);
    }

    private ControlDecision CoverExceedance(Dictionary<int, NodePower> loads, PowerFlowResult flowWithoutControl, double timeStepHours)
    {
        // Granice se računaju jednom, iz stanja baterije na početku koraka.
        double maxDischargeKw = _battery.GetMaxDischargePowerKw(timeStepHours);
        double maxGeneratorKw = _generator.Parameters.NominalPowerKw;

        // Prva procena: koliko je snaga na korenu iznad granice bez upravljanja.
        double requiredKw = flowWithoutControl.RootActivePowerKw - _gridLimitKw;

        for (int iteration = 1; iteration <= MaxCorrectionIterations; iteration++)
        {
            // Prvo baterija, pa agregat za ostatak:
            // P_bat = min(potrebno, P_dis_max, (E − E_min)·η_dis/Δt)   (oba ograničenja su u maxDischargeKw)
            // P_gen = min(ostatak, P_gen_nom)
            double dischargeKw = Math.Clamp(requiredKw, 0.0, maxDischargeKw);
            double generatorKw = _generator.Dispatch(requiredKw - dischargeKw);

            var flow = _powerFlow.Solve(WithInjections(loads, dischargeKw, generatorKw));
            double excessKw = flow.RootActivePowerKw - _gridLimitKw;
            bool atMaximum = dischargeKw >= maxDischargeKw && generatorKw >= maxGeneratorKw;

            // Gotovo ako je snaga na granici, ili ako je ostala iznad nje, a više se ne može dati.
            if (Math.Abs(excessKw) < PowerToleranceKw || (atMaximum && excessKw > 0))
            {
                _battery.Discharge(dischargeKw, timeStepHours);
                return new ControlDecision
                {
                    GridPowerWithoutControlKw = flowWithoutControl.RootActivePowerKw,
                    DischargePowerKw = dischargeKw,
                    ChargePowerKw = 0.0,
                    GeneratorPowerKw = generatorKw,
                    UncoveredExcessKw = Math.Abs(excessKw) < PowerToleranceKw ? 0.0 : excessKw,
                    PowerFlow = flow,
                };
            }

            // Korekcija: injekcija u čvoru 1 smanjuje i gubitke na vodu 0–1, pa se snaga na korenu
            // ne promeni tačno za iznos injekcije. Razlika do granice dodaje se proceni.
            requiredKw += excessKw;
        }

        throw NotConverged("pražnjenja");
    }

    private ControlDecision ChargeIfPossible(Dictionary<int, NodePower> loads, PowerFlowResult flowWithoutControl, double timeStepHours)
    {
        double maxChargeKw = _battery.GetMaxChargePowerKw(timeStepHours);

        if (maxChargeKw <= 0)
            return Decision(flowWithoutControl, chargeKw: 0.0, flowWithoutControl);

        // Prva procena: P_chg = granica − P_koren; snaga punjenja ne sme da napravi novo prekoračenje.
        double targetKw = _gridLimitKw - flowWithoutControl.RootActivePowerKw;

        for (int iteration = 1; iteration <= MaxCorrectionIterations; iteration++)
        {
            // P_chg = min(granica − P_koren, P_chg_max, (E_max − E)/(η_chg·Δt))   (poslednja dva su u maxChargeKw)
            double chargeKw = Math.Clamp(targetKw, 0.0, maxChargeKw);

            // Punjenje je dodatno opterećenje u čvoru baterije, pa ulazi kao pozitivna snaga.
            var flow = _powerFlow.Solve(WithInjections(loads, -chargeKw, generatorKw: 0.0));
            double excessKw = flow.RootActivePowerKw - _gridLimitKw;

            // Gotovo ako punjenje ne prelazi granicu i ako je ili stiglo do granice ili do najveće dozvoljene snage.
            // Ne „dopunjava" se do granice kada baterija ne može da primi više.
            bool belowLimit = excessKw < PowerToleranceKw;
            bool atLimitOrMaximum = excessKw > -PowerToleranceKw || chargeKw >= maxChargeKw;
            if (belowLimit && atLimitOrMaximum)
            {
                _battery.Charge(chargeKw, timeStepHours);
                return Decision(flowWithoutControl, chargeKw, flow);
            }

            // Punjenje povećava i gubitke na vodu 0–1, pa se procena ispravlja za razliku do granice.
            targetKw -= excessKw;
        }

        throw NotConverged("punjenja");
    }

    private static ControlDecision Decision(PowerFlowResult flowWithoutControl, double chargeKw, PowerFlowResult flow) => new()
    {
        GridPowerWithoutControlKw = flowWithoutControl.RootActivePowerKw,
        DischargePowerKw = 0.0,
        ChargePowerKw = chargeKw,
        GeneratorPowerKw = 0.0,
        UncoveredExcessKw = 0.0,
        PowerFlow = flow,
    };

    // Baterija i agregat ulaze u tokove snaga kao negativno opterećenje u svom čvoru (samo aktivna snaga, Q = 0).
    // batteryKw > 0 je pražnjenje, batteryKw < 0 je punjenje.
    private Dictionary<int, NodePower> WithInjections(Dictionary<int, NodePower> loads, double batteryKw, double generatorKw)
    {
        var powers = new Dictionary<int, NodePower>(loads);
        AddActivePower(powers, _batteryNodeId, -batteryKw);
        AddActivePower(powers, _generatorNodeId, -generatorKw);
        return powers;
    }

    private static void AddActivePower(Dictionary<int, NodePower> powers, int nodeId, double activePowerKw)
    {
        var current = powers.GetValueOrDefault(nodeId);
        powers[nodeId] = current with { ActivePowerKw = current.ActivePowerKw + activePowerKw };
    }

    private InvalidOperationException NotConverged(string what) => new(
        $"Korekcija snage {what} nije konvergirala za {MaxCorrectionIterations} iteracija " +
        $"(granica {_gridLimitKw.ToString("0.##", CultureInfo.InvariantCulture)} kW).");
}

using PeakShaving.Core.Models;

namespace PeakShaving.Core.Simulation;

/// <summary>
/// Odluka kontrolera u jednom koraku: koliko se baterija prazni ili puni, koliko radi agregat
/// i koliki je deo prekoračenja ostao nepokriven. Sadrži i tokove snaga posle odluke.
/// Pravi je PeakShavingController, a Simulator je pretvara u SimulationStep.
/// </summary>
public sealed record ControlDecision
{
    /// <summary>Snaga na napojnoj tački bez baterije i agregata [kW] — po njoj se prepoznaje prekoračenje.</summary>
    public required double GridPowerWithoutControlKw { get; init; }

    /// <summary>P_bat — snaga pražnjenja baterije [kW], gledano sa strane mreže.</summary>
    public required double DischargePowerKw { get; init; }

    /// <summary>P_chg — snaga punjenja baterije [kW], gledano sa strane mreže.</summary>
    public required double ChargePowerKw { get; init; }

    /// <summary>P_gen — snaga agregata [kW].</summary>
    public required double GeneratorPowerKw { get; init; }

    /// <summary>Koliko je snaga na korenu ostala iznad granice kada su baterija i agregat dali najviše što mogu [kW].</summary>
    public required double UncoveredExcessKw { get; init; }

    /// <summary>Tokovi snaga sa konačnom odlukom (snaga na korenu, gubici, naponi).</summary>
    public required PowerFlowResult PowerFlow { get; init; }
}

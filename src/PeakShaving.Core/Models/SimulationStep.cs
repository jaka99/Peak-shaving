namespace PeakShaving.Core.Models;

/// <summary>
/// Rezultat jednog koraka simulacije: opterećenje, snaga iz mreže bez upravljanja i sa njim,
/// odluke o bateriji i agregatu, energija baterije posle koraka, gubici i naponi.
/// Pravi ga Simulator; u fazi 4 iz niza ovih koraka računa se obračun, a u fazi 6 crtaju grafici.
/// </summary>
public sealed record SimulationStep
{
    /// <summary>Početak koraka.</summary>
    public required DateTime Timestamp { get; init; }

    /// <summary>Ukupno opterećenje data centra [kW].</summary>
    public required double LoadKw { get; init; }

    /// <summary>Snaga na napojnoj tački da nema baterije ni agregata [kW].</summary>
    public required double GridPowerWithoutControlKw { get; init; }

    /// <summary>Snaga preuzeta iz javne mreže na napojnoj tački, sa upravljanjem [kW].</summary>
    public required double GridPowerKw { get; init; }

    /// <summary>P_bat — snaga pražnjenja baterije [kW].</summary>
    public required double DischargePowerKw { get; init; }

    /// <summary>P_chg — snaga punjenja baterije [kW].</summary>
    public required double ChargePowerKw { get; init; }

    /// <summary>P_gen — snaga agregata [kW].</summary>
    public required double GeneratorPowerKw { get; init; }

    /// <summary>Energija baterije na kraju koraka E [kWh].</summary>
    public required double BatteryEnergyKwh { get; init; }

    /// <summary>Ukupni gubici aktivne snage u vodovima [kW].</summary>
    public required double LineLossKw { get; init; }

    /// <summary>Deo prekoračenja koji baterija i agregat nisu mogli da pokriju [kW]; 0 ako je pokriveno.</summary>
    public required double UncoveredExcessKw { get; init; }

    /// <summary>Napon svakog čvora [kV], po oznaci čvora.</summary>
    public required IReadOnlyDictionary<int, double> NodeVoltagesKv { get; init; }
}

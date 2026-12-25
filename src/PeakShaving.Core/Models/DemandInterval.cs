namespace PeakShaving.Core.Models;

/// <summary>
/// Jedan petnaestominutni interval obračuna: početak (poravnat sa satom, npr. 10:15) i srednja
/// snaga preuzeta iz mreže u tom intervalu. Najveći od ovih proseka je obračunska snaga.
/// Pravi ga DemandCalculator; u fazi 6 se crta na grafiku.
/// </summary>
public sealed record DemandInterval
{
    /// <summary>Početak intervala (:00, :15, :30 ili :45).</summary>
    public required DateTime Start { get; init; }

    /// <summary>Srednja snaga iz mreže u intervalu [kW].</summary>
    public required double AveragePowerKw { get; init; }

    /// <summary>Broj uzoraka u intervalu (manji od punog samo na početku ili kraju profila).</summary>
    public required int SampleCount { get; init; }
}

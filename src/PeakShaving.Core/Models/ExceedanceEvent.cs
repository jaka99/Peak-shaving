namespace PeakShaving.Core.Models;

/// <summary>
/// Jedno prekoračenje granice: niz uzastopnih koraka u kojima bi snaga iz mreže bez upravljanja
/// bila veća od granice. Pamti i stanje baterije na početku, jer od njega zavisi da li je granica
/// stvarno ostvarena — specifikacija to posebno naglašava. Pravi ga SummaryCalculator.
/// </summary>
public sealed record ExceedanceEvent
{
    /// <summary>Početak prvog koraka prekoračenja.</summary>
    public required DateTime Start { get; init; }

    public required int StepCount { get; init; }

    /// <summary>Trajanje prekoračenja [h].</summary>
    public required double DurationHours { get; init; }

    /// <summary>Najveći iznos za koji bi snaga bez upravljanja bila iznad granice [kW].</summary>
    public required double MaxExcessKw { get; init; }

    /// <summary>Energija baterije neposredno pre prvog koraka prekoračenja [kWh].</summary>
    public required double BatteryEnergyAtStartKwh { get; init; }

    /// <summary>Isto, kao stanje napunjenosti [%] — samo za prikaz.</summary>
    public required double BatteryStateOfChargeAtStartPercent { get; init; }

    /// <summary>Da li su baterija i agregat pokrili celo prekoračenje (nijedan korak nije ostao iznad granice).</summary>
    public required bool IsCovered { get; init; }
}

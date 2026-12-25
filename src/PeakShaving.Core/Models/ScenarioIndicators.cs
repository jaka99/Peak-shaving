namespace PeakShaving.Core.Models;

/// <summary>
/// Pokazatelji jedne simulacije („bez upravljanja" ili „sa upravljanjem"), kako ih traži
/// specifikacija za tabelarni pregled. Pravi ih SummaryCalculator; u fazi 6 su kolone tabele u prozoru.
/// </summary>
public sealed record ScenarioIndicators
{
    /// <summary>Obračunska snaga — najveći petnaestominutni prosek snage iz mreže [kW].</summary>
    public required double BillingDemandKw { get; init; }

    /// <summary>Energija preuzeta iz mreže [kWh]; u njoj su već gubici u vodovima i u bateriji.</summary>
    public required double GridEnergyKwh { get; init; }

    /// <summary>Trošak energije iz mreže [din], po jedinstvenoj ceni ili po tarifi za svaki sat.</summary>
    public required double EnergyCostRsd { get; init; }

    /// <summary>Broj prekoračenja granice (nizova uzastopnih koraka iznad granice).</summary>
    public required int ExceedanceCount { get; init; }

    /// <summary>Ukupno trajanje prekoračenja [h].</summary>
    public required double ExceedanceDurationHours { get; init; }

    /// <summary>Broj prekoračenja koja nisu u potpunosti pokrivena.</summary>
    public required int UncoveredExceedanceCount { get; init; }

    /// <summary>Energija koju je baterija isporučila u mrežu [kWh].</summary>
    public required double BatteryDischargedEnergyKwh { get; init; }

    /// <summary>Energija uzeta iz mreže za punjenje baterije [kWh].</summary>
    public required double BatteryChargedEnergyKwh { get; init; }

    /// <summary>Gubici u bateriji pri punjenju i pražnjenju [kWh] — samo za prikaz, već su u energiji iz mreže.</summary>
    public required double BatteryLossKwh { get; init; }

    /// <summary>Energija proizvedena u agregatu [kWh].</summary>
    public required double GeneratorEnergyKwh { get; init; }

    /// <summary>Broj angažovanja agregata (uzastopni koraci rada broje se kao jedno).</summary>
    public required int GeneratorStartCount { get; init; }

    /// <summary>Gubici energije u vodovima mreže [kWh].</summary>
    public required double LineLossKwh { get; init; }
}

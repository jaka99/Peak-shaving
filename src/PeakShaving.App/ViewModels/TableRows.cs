namespace PeakShaving.App.ViewModels;

// Redovi tabela u prozoru. Sadrže samo gotov tekst za prikaz (brojevi su već formatirani u
// MainViewModel-u), pa tabela u XAML-u samo prikazuje kolone. Ništa se ovde ne računa.

/// <summary>Jedan red tabele pokazatelja: naziv i vrednost bez upravljanja i sa upravljanjem.</summary>
public sealed record IndicatorRow(string Name, string WithoutControl, string WithControl);

/// <summary>Jedan red spiska prekoračenja, sa stanjem baterije na početku prekoračenja.</summary>
public sealed record ExceedanceRow(
    string Start, string Duration, string MaxExcess, string BatteryEnergy, string StateOfCharge, string Covered);

/// <summary>Jedan red tabele poređenja granica (scenario 5 i what-if analiza).</summary>
public sealed record LimitRow(
    string GridLimit, string BillingDemand, string ExceedanceCount, string UncoveredCount,
    string DemandSavings, string EnergySavings, string GeneratorCost, string NetSavings);

namespace PeakShaving.Core;

/// <summary>
/// Preračunavanje jedinica na jednom mestu. Jezgro interno radi u kW, kvar, kV i Ω,
/// ali formule tokova snaga sa tim jedinicama daju rezultat u W (gubici) i u V (pad napona).
/// Koristi je RadialPowerFlow (faza 2), da se faktor 1000 ne bi ručno pisao po kodu.
/// </summary>
public static class UnitConversion
{
    public const double WattsPerKilowatt = 1000.0;
    public const double VoltsPerKilovolt = 1000.0;

    // Izraz R · (P² + Q²) / U² sa R [Ω], P [kW], Q [kvar], U [kV] daje W:
    // Ω · kW² / kV² = Ω · (10³ W)² / (10³ V)² = Ω · W² / V² = W.
    public static double WattsToKilowatts(double powerW) => powerW / WattsPerKilowatt;

    // Izraz (P · R + Q · X) / U sa P [kW], R [Ω], U [kV] daje V:
    // kW · Ω / kV = 10³ W · Ω / 10³ V = W · Ω / V = V.
    public static double VoltsToKilovolts(double voltageV) => voltageV / VoltsPerKilovolt;
}

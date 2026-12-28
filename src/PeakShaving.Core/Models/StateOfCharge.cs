namespace PeakShaving.Core.Models;

/// <summary>
/// Preračunavanje između stanja napunjenosti baterije (SoC, u %) i energije (kWh).
/// Jezgro uvek radi sa energijom; procenat postoji samo za korisnika. Koristi ga prozor,
/// jer se granice baterije u njemu zadaju u procentima, kao u specifikaciji.
/// </summary>
public static class StateOfCharge
{
    // E = SoC / 100 · C     SoC [%], C [kWh] → E [kWh]
    public static double ToEnergyKwh(double stateOfChargePercent, double capacityKwh) =>
        stateOfChargePercent / 100.0 * capacityKwh;

    // SoC = E / C · 100     E [kWh], C [kWh] → SoC [%]
    public static double ToPercent(double energyKwh, double capacityKwh) =>
        energyKwh / capacityKwh * 100.0;
}

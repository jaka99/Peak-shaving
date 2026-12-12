namespace PeakShaving.Core.Models;

/// <summary>
/// Snaga u jednom čvoru mreže u jednom trenutku, ulaz u proračun tokova snaga.
/// Pozitivna vrednost je potrošnja (opterećenje), negativna je injekcija u mrežu
/// (pražnjenje baterije, agregat). Prave je LoadDistribution i, u fazi 3, simulator.
/// </summary>
public readonly record struct NodePower(double ActivePowerKw, double ReactivePowerKvar);

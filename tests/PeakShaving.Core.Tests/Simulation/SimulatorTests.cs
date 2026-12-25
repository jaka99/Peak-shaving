using PeakShaving.Core.Models;
using PeakShaving.Core.Simulation;
using PeakShaving.Core.Tests.PowerFlow;

namespace PeakShaving.Core.Tests.Simulation;

/// <summary>
/// Testovi simulatora i kontrolera (pravilo sa pragom). Prvi test je ručna tabela od 4 koraka
/// iz faze 3 u PLAN.md, na mreži bez gubitaka; ostali proveravaju ograničenja baterije i
/// rad iterativne korekcije na mreži sa gubicima.
/// </summary>
public class SimulatorTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0);

    // Parametri iz faze 3 u PLAN.md.
    private static SimulationParameters PlanParameters(double initialEnergyKwh = 120) => new()
    {
        GridLimitKw = 1100,
        Battery = new BatteryParameters
        {
            CapacityKwh = 200,
            MinEnergyKwh = 40,
            MaxEnergyKwh = 200,
            MaxChargePowerKw = 100,
            MaxDischargePowerKw = 100,
            ChargeEfficiency = 0.95,
            DischargeEfficiency = 0.95,
            InitialEnergyKwh = initialEnergyKwh,
        },
        Generator = new GeneratorParameters { NominalPowerKw = 250 },
        Prices = new PriceParameters { DemandPriceRsdPerKwMonth = 1000, EnergyPriceRsdPerKwh = 15, GeneratorPriceRsdPerKwh = 40 },
    };

    // Profil sa korakom od 15 min (Δt = 0,25 h).
    private static LoadProfile Profile(params double[] loadsKw) =>
        new(loadsKw.Select((loadKw, i) => new LoadSample(Start.AddMinutes(15 * i), loadKw)));

    private static LoadProfile RandomProfile(int seed, int count, double minKw, double maxKw)
    {
        // Fiksni seed: isti „nasumični" profil pri svakom pokretanju, pa je test ponovljiv.
        var random = new Random(seed);
        return Profile(Enumerable.Range(0, count).Select(_ => minKw + random.NextDouble() * (maxKw - minKw)).ToArray());
    }

    [Fact]
    public void FourSteps_LosslessNetwork_MatchesHandCalculatedTable()
    {
        // PLAN.md, faza 3, test 1 (mreža bez gubitaka, R = X = 0):
        // | Korak | Opterećenje | P_dis | P_gen | P_chg | E posle   | Iz mreže |
        // | 1     | 1000        | 0     | 0     | 100   | 143,7500  | 1100     |
        // | 2     | 1400        | 100   | 200   | 0     | 117,4342  | 1100     |
        // | 3     | 1400        | 100   | 200   | 0     |  91,1184  | 1100     |
        // | 4     |  900        | 0     | 0     | 100   | 114,8684  | 1000     |
        var result = Simulator.Run(Profile(1000, 1400, 1400, 900), TestNetworks.TwoNode(0, 0), PlanParameters());

        double[] expectedDischarge = [0, 100, 100, 0];
        double[] expectedGenerator = [0, 200, 200, 0];
        double[] expectedCharge = [100, 0, 0, 100];
        double[] expectedEnergy = [143.7500, 117.4342, 91.1184, 114.8684];
        double[] expectedGrid = [1100, 1100, 1100, 1000];

        Assert.Equal(4, result.Steps.Count);
        for (int i = 0; i < 4; i++)
        {
            var step = result.Steps[i];
            Assert.Equal(expectedDischarge[i], step.DischargePowerKw, tolerance: 0.01);
            Assert.Equal(expectedGenerator[i], step.GeneratorPowerKw, tolerance: 0.01);
            Assert.Equal(expectedCharge[i], step.ChargePowerKw, tolerance: 0.01);
            Assert.Equal(expectedEnergy[i], step.BatteryEnergyKwh, tolerance: 0.001);
            Assert.Equal(expectedGrid[i], step.GridPowerKw, tolerance: 0.01);
            Assert.Equal(0.0, step.UncoveredExcessKw);
        }

        // Snaga bez upravljanja je samo opterećenje (nema gubitaka).
        Assert.Equal([1000.0, 1400.0, 1400.0, 900.0], result.Steps.Select(s => s.GridPowerWithoutControlKw));
    }

    [Fact]
    public void BatteryLimitedByEnergy_GeneratorCoversRest()
    {
        // E₀ = 50 kWh: baterija može najviše (50 − 40) · 0,95 / 0,25 = 38 kW.
        // Opterećenje 1300 kW: potrebno 200 kW → baterija 38 kW, agregat 162 kW, baterija ostaje na E_min.
        var result = Simulator.Run(Profile(1300, 1000), TestNetworks.TwoNode(0, 0), PlanParameters(initialEnergyKwh: 50));
        var step = result.Steps[0];

        Assert.Equal(38.0, step.DischargePowerKw, tolerance: 0.01);
        Assert.Equal(162.0, step.GeneratorPowerKw, tolerance: 0.01);
        Assert.Equal(1100.0, step.GridPowerKw, tolerance: 0.01);
        Assert.Equal(40.0, step.BatteryEnergyKwh, precision: 9);
        Assert.Equal(0.0, step.UncoveredExcessKw);
    }

    [Fact]
    public void BatteryAndGeneratorInsufficient_ExcessIsRecordedAsUncovered()
    {
        // PLAN.md, faza 3, test 5: opterećenje 1500 kW, potrebno 400 kW.
        // Baterija 100 kW + agregat 250 kW = 350 kW → nepokriveno 50 kW, iz mreže 1150 kW.
        var result = Simulator.Run(Profile(1500, 1000), TestNetworks.TwoNode(0, 0), PlanParameters());
        var step = result.Steps[0];

        Assert.Equal(100.0, step.DischargePowerKw, tolerance: 0.01);
        Assert.Equal(250.0, step.GeneratorPowerKw, tolerance: 0.01);
        Assert.Equal(1150.0, step.GridPowerKw, tolerance: 0.01);
        Assert.Equal(50.0, step.UncoveredExcessKw, tolerance: 0.01);
    }

    [Fact]
    public void RandomProfile_EnergyStaysWithinLimits_AndNeverChargesAndDischargesTogether()
    {
        // PLAN.md, faza 3, testovi 2 i 3: 10 dana sa korakom 15 min, mreža sa gubicima.
        var parameters = PlanParameters();
        var result = Simulator.Run(RandomProfile(seed: 42, count: 960, minKw: 700, maxKw: 1600), TestNetworks.Example(), parameters);

        Assert.All(result.Steps, step =>
        {
            Assert.InRange(step.BatteryEnergyKwh, parameters.Battery.MinEnergyKwh, parameters.Battery.MaxEnergyKwh);
            Assert.False(step.DischargePowerKw > 0 && step.ChargePowerKw > 0,
                $"U koraku {step.Timestamp:s} baterija se istovremeno puni i prazni.");
        });

        // Profil je izabran tako da ima i pražnjenja i punjenja, inače test ne bi ništa proverio.
        Assert.Contains(result.Steps, s => s.DischargePowerKw > 0);
        Assert.Contains(result.Steps, s => s.ChargePowerKw > 0);
    }

    [Fact]
    public void NetworkWithLosses_EnoughCapacity_GridPowerNeverExceedsLimit()
    {
        // PLAN.md, faza 3, test 4. Agregat od 400 kW sam pokriva najveće moguće prekoračenje
        // (1300 − 1100 = 200 kW plus gubici), pa nepokrivenih prekoračenja ne sme biti.
        var parameters = PlanParameters() with { Generator = new GeneratorParameters { NominalPowerKw = 400 } };
        var result = Simulator.Run(RandomProfile(seed: 7, count: 960, minKw: 600, maxKw: 1300), TestNetworks.Example(), parameters);

        Assert.All(result.Steps, step =>
        {
            Assert.True(step.GridPowerKw <= 1100 + 0.01, $"U koraku {step.Timestamp:s} snaga iz mreže je {step.GridPowerKw} kW.");
            Assert.Equal(0.0, step.UncoveredExcessKw);
        });

        // Iterativna korekcija: kada je bilo prekoračenja, snaga se spušta tačno na granicu (±0,01 kW),
        // a ne ispod nje — baterija i agregat ne daju više nego što treba, iako smanjuju i gubitke.
        var exceedances = result.Steps.Where(s => s.GridPowerWithoutControlKw > 1100).ToList();
        Assert.NotEmpty(exceedances);
        Assert.All(exceedances, step => Assert.Equal(1100.0, step.GridPowerKw, tolerance: 0.01));
    }

    [Fact]
    public void NetworkWithLosses_InjectionNeededIsLessThanExcessWithoutControl()
    {
        // Na mreži sa gubicima baterija smanjuje i gubitke na vodu 0–1 (faza 2, test 4),
        // pa je za isto smanjenje snage na korenu potrebna nešto manja injekcija.
        var result = Simulator.Run(Profile(1300, 1000), TestNetworks.Example(), PlanParameters());
        var step = result.Steps[0];
        double excessWithoutControlKw = step.GridPowerWithoutControlKw - 1100;

        Assert.Equal(1100.0, step.GridPowerKw, tolerance: 0.01);
        Assert.True(step.DischargePowerKw + step.GeneratorPowerKw < excessWithoutControlKw);
    }

    [Fact]
    public void FullBattery_WithoutExceedance_DoesNotCharge()
    {
        var result = Simulator.Run(Profile(900, 900), TestNetworks.TwoNode(0, 0), PlanParameters(initialEnergyKwh: 200));

        Assert.All(result.Steps, step =>
        {
            Assert.Equal(0.0, step.ChargePowerKw);
            Assert.Equal(900.0, step.GridPowerKw, tolerance: 1e-9);
        });
    }

    [Fact]
    public void Steps_RecordTimestampLoadLossesAndVoltages()
    {
        var network = TestNetworks.Example();
        var result = Simulator.Run(Profile(1000, 1050), network, PlanParameters());

        Assert.Equal(0.25, result.TimeStepHours);
        Assert.Equal(Start.AddMinutes(15), result.Steps[1].Timestamp);
        Assert.Equal(1050.0, result.Steps[1].LoadKw);
        Assert.True(result.Steps[1].LineLossKw > 0);
        Assert.Equal(network.Nodes.Count, result.Steps[1].NodeVoltagesKv.Count);
    }
}

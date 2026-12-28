using System.Text;
using PeakShaving.Core.IO;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.IO;

/// <summary>
/// Testovi čitanja fajla scenarija. Svaki test pravi privremeni folder sa mrežom, profilom,
/// tarifom i scenarijom, jer scenario na ostale fajlove upućuje relativnim putanjama.
/// </summary>
public sealed class ScenarioReaderTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("peakshaving-scenario-").FullName;

    public ScenarioReaderTests()
    {
        File.WriteAllText(Path.Combine(_directory, "network.json"),
            """
            { "rootVoltageKv": 10.0,
              "nodes": [
                { "id": 0, "name": "Napojna tačka" },
                { "id": 1, "name": "Sabirnica", "parentId": 0, "resistanceOhm": 0.5, "reactanceOhm": 1.0,
                  "loadShare": 1.0, "powerFactor": 0.95, "hasBattery": true, "hasGenerator": true } ] }
            """);

        Directory.CreateDirectory(Path.Combine(_directory, "profiles"));
        File.WriteAllText(Path.Combine(_directory, "profiles", "day.csv"),
            "timestamp,load_kw\n2026-03-02T00:00:00,1000\n2026-03-02T00:15:00,1200.5\n");

        var tariff = new StringBuilder("hour,price_rsd_per_kwh\n");
        for (int hour = 0; hour < 24; hour++)
            tariff.Append($"{hour},{(hour < 7 ? "10" : "18.5")}\n");
        File.WriteAllText(Path.Combine(_directory, "tariff.csv"), tariff.ToString());
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private const string Battery =
        """
        "battery": { "capacityKwh": 500, "minEnergyKwh": 50, "maxEnergyKwh": 475,
                     "maxChargePowerKw": 150, "maxDischargePowerKw": 250,
                     "chargeEfficiency": 0.95, "dischargeEfficiency": 0.95, "initialEnergyKwh": 400 }
        """;

    private const string GeneratorAndPrices =
        """
        "generator": { "nominalPowerKw": 300 },
        "prices": { "demandPriceRsdPerKwMonth": 1000, "energyPriceRsdPerKwh": 15, "generatorPriceRsdPerKwh": 40 }
        """;

    // Ispravan scenario; „extra" se umeće pre baterije, da bi testovi mogli da dodaju ili pokvare polja.
    private static string ScenarioJson(string extra = "", string battery = Battery) =>
        $$"""
        {
          // Komentari su dozvoljeni, kao u fajlu mreže.
          "name": "Probni scenario",
          "description": "Za testove.",
          "networkFile": "network.json",
          "profileFile": "profiles/day.csv",
          "gridLimitKw": 1100,
          {{extra}}
          {{battery}},
          {{GeneratorAndPrices}}
        }
        """;

    private Scenario ReadScenario(string json)
    {
        string path = Path.Combine(_directory, "scenario.json");
        File.WriteAllText(path, json);
        return ScenarioReader.ReadFromFile(path);
    }

    [Fact]
    public void Read_ValidScenario_LoadsAllParts()
    {
        var scenario = ReadScenario(ScenarioJson());

        Assert.Equal("Probni scenario", scenario.Name);
        Assert.Equal("Za testove.", scenario.Description);
        Assert.Equal(2, scenario.Network.Nodes.Count);
        Assert.Equal(1200.5, scenario.Profile.Samples[1].LoadKw);
        Assert.Equal(1100, scenario.Parameters.GridLimitKw);
        Assert.Equal(500, scenario.Parameters.Battery.CapacityKwh);
        Assert.Equal(400, scenario.Parameters.Battery.InitialEnergyKwh);
        Assert.Equal(300, scenario.Parameters.Generator.NominalPowerKw);
        Assert.Equal(40, scenario.Parameters.Prices.GeneratorPriceRsdPerKwh);
        Assert.Null(scenario.Parameters.Prices.HourlyEnergyPricesRsdPerKwh);
        Assert.Null(scenario.GridLimitsKw);
    }

    [Fact]
    public void Read_TariffFile_IsLoadedIntoPrices()
    {
        var scenario = ReadScenario(ScenarioJson(""" "tariffFile": "tariff.csv", """));

        var tariff = scenario.Parameters.Prices.HourlyEnergyPricesRsdPerKwh;
        Assert.NotNull(tariff);
        Assert.Equal(10.0, tariff[6]);
        Assert.Equal(18.5, tariff[7]);
    }

    [Fact]
    public void Read_GridLimitList_IsLoaded()
    {
        var scenario = ReadScenario(ScenarioJson(""" "gridLimitsKw": [1050, 1100, 1150.5], """));

        Assert.Equal([1050.0, 1100.0, 1150.5], scenario.GridLimitsKw);
    }

    [Fact]
    public void Read_MissingBatteryField_IsRejected()
    {
        string battery = Battery.Replace("\"initialEnergyKwh\": 400", "\"initialEnergyKwhh\": 400");

        Assert.Throws<InvalidDataException>(() => ReadScenario(ScenarioJson(battery: battery)));
    }

    [Fact]
    public void Read_UnknownField_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => ReadScenario(ScenarioJson(""" "gridLimitKW": 5, """)));
    }

    [Fact]
    public void Read_MissingProfileFile_IsRejectedWithFileName()
    {
        string json = ScenarioJson().Replace("profiles/day.csv", "profiles/missing.csv");

        var exception = Assert.Throws<InvalidDataException>(() => ReadScenario(json));
        Assert.Contains("missing.csv", exception.Message);
    }

    [Fact]
    public void Read_InvalidParameters_AreRejected()
    {
        // Početna energija 600 kWh je veća od E_max = 475 kWh.
        string battery = Battery.Replace("\"initialEnergyKwh\": 400", "\"initialEnergyKwh\": 600");

        Assert.Throws<InvalidDataException>(() => ReadScenario(ScenarioJson(battery: battery)));
    }

    [Fact]
    public void Read_NonPositiveLimitInList_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => ReadScenario(ScenarioJson(""" "gridLimitsKw": [1100, 0], """)));
    }

    [Fact]
    public void Read_MissingGridLimit_IsRejected()
    {
        string json = ScenarioJson().Replace("\"gridLimitKw\": 1100,", "");

        var exception = Assert.Throws<InvalidDataException>(() => ReadScenario(json));
        Assert.Contains("gridLimitKw", exception.Message);
    }
}

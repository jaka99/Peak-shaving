using System.Text.Json;
using System.Text.Json.Serialization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.IO;

/// <summary>
/// Čita scenario iz JSON fajla: naziv, opis, putanje do mreže, profila i (opciono) tarife, granicu
/// i parametre baterije, agregata i cena. Putanje su relativne u odnosu na folder JSON fajla.
/// Mrežu, profil i tarifu čitaju postojeći čitači; ispravnost parametara proverava SimulationParameters.
/// Koristi ga App pri učitavanju scenarija i testovi scenarija.
/// </summary>
public static class ScenarioReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Polje sa slovnom greškom prijavljuje se kao greška, kao i kod mreže.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <exception cref="InvalidDataException">Scenario ili neki od fajlova na koje upućuje nije ispravan.</exception>
    public static Scenario ReadFromFile(string path)
    {
        string fullPath = Path.GetFullPath(path);
        using var reader = new StreamReader(fullPath);
        return Read(reader, Path.GetDirectoryName(fullPath)!);
    }

    /// <param name="baseDirectory">Folder u odnosu na koji se tumače putanje iz scenarija.</param>
    /// <exception cref="InvalidDataException">Scenario ili neki od fajlova na koje upućuje nije ispravan.</exception>
    public static Scenario Read(TextReader reader, string baseDirectory)
    {
        ScenarioFile? file;
        try
        {
            // System.Text.Json brojeve uvek čita sa decimalnom tačkom, nezavisno od kulture.
            // Zapisi BatteryParameters, GeneratorParameters i PriceParameters čitaju se direktno:
            // njihova svojstva su „required", pa serializer sam prijavi polje koje nedostaje.
            file = JsonSerializer.Deserialize<ScenarioFile>(reader.ReadToEnd(), Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Scenario: neispravan JSON — {ex.Message}", ex);
        }

        if (file is null)
            throw new InvalidDataException("Scenario: fajl je prazan.");

        string name = Required(file.Name, "name");
        string networkFile = Required(file.NetworkFile, "networkFile");
        string profileFile = Required(file.ProfileFile, "profileFile");
        double gridLimitKw = Required(file.GridLimitKw, "gridLimitKw");
        var battery = Required(file.Battery, "battery");
        var generator = Required(file.Generator, "generator");
        var prices = Required(file.Prices, "prices");

        if (file.TariffFile is { } tariffFile)
        {
            // Tarifa se zadaje ili fajlom ili direktno u cenama — ne oba puta, da ne bi bilo nejasno koja važi.
            if (prices.HourlyEnergyPricesRsdPerKwh is not null)
                throw new InvalidDataException("Scenario: tarifa je zadata i fajlom (tariffFile) i u cenama; zadaj je samo jednom.");
            prices = prices with { HourlyEnergyPricesRsdPerKwh = ReadReferenced(baseDirectory, tariffFile, TariffReader.ReadFromFile) };
        }

        var parameters = new SimulationParameters
        {
            GridLimitKw = gridLimitKw,
            Battery = battery,
            Generator = generator,
            Prices = prices,
        };

        try
        {
            parameters.Validate();
            if (file.GridLimitsKw is { } limits)
            {
                if (limits.Count == 0)
                    throw new ArgumentException("Lista granica (gridLimitsKw) ne sme biti prazna.");
                if (limits.Any(limit => !(limit > 0)))
                    throw new ArgumentException("Sve granice u listi gridLimitsKw moraju biti veće od 0 kW.");
            }
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"Scenario nije ispravan: {ex.Message}", ex);
        }

        return new Scenario
        {
            Name = name,
            Description = file.Description ?? "",
            Network = ReadReferenced(baseDirectory, networkFile, NetworkReader.ReadFromFile),
            Profile = ReadReferenced(baseDirectory, profileFile, CsvProfileReader.ReadFromFile),
            Parameters = parameters,
            GridLimitsKw = file.GridLimitsKw,
        };
    }

    // Čita fajl na koji scenario upućuje. Greška u tom fajlu već je InvalidDataException sa jasnom porukom;
    // ovde se samo dodaje kom fajlu pripada, a fajl koji ne postoji se prijavljuje istim tipom izuzetka.
    private static T ReadReferenced<T>(string baseDirectory, string relativePath, Func<string, T> read)
    {
        string path = Path.GetFullPath(Path.Combine(baseDirectory, relativePath));
        try
        {
            return read(path);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new InvalidDataException($"Scenario: ne postoji fajl „{relativePath}\" ({path}).", ex);
        }
        catch (InvalidDataException ex)
        {
            throw new InvalidDataException($"Scenario, fajl „{relativePath}\": {ex.Message}", ex);
        }
    }

    private static T Required<T>(T? value, string fieldName) where T : class =>
        value ?? throw new InvalidDataException($"Scenario: nedostaje {fieldName}.");

    private static double Required(double? value, string fieldName) =>
        value ?? throw new InvalidDataException($"Scenario: nedostaje {fieldName}.");

    // Klasa koja tačno odgovara obliku JSON fajla. Polja su nullable, da bi se razlikovalo
    // „polje nije zadato" od „polje je 0".
    private sealed class ScenarioFile
    {
        public string? Name { get; set; }
        public string? Description { get; set; }
        public string? NetworkFile { get; set; }
        public string? ProfileFile { get; set; }
        public string? TariffFile { get; set; }
        public double? GridLimitKw { get; set; }
        public List<double>? GridLimitsKw { get; set; }
        public BatteryParameters? Battery { get; set; }
        public GeneratorParameters? Generator { get; set; }
        public PriceParameters? Prices { get; set; }
    }
}

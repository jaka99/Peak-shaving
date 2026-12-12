using System.Globalization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.IO;

/// <summary>
/// Čita profil opterećenja iz CSV fajla sa zaglavljem „timestamp,load_kw".
/// Brojevi se uvek čitaju sa decimalnom tačkom (InvariantCulture), nezavisno od podešavanja
/// Windowsa. Svaka greška u fajlu prijavljuje se sa brojem reda. Koristi ga App pri učitavanju profila.
/// </summary>
public static class CsvProfileReader
{
    private const string ExpectedHeader = "timestamp,load_kw";

    /// <exception cref="InvalidDataException">Fajl nije u očekivanom formatu ili profil nije ispravan.</exception>
    public static LoadProfile ReadFromFile(string path)
    {
        using var reader = new StreamReader(path);
        return Read(reader);
    }

    /// <exception cref="InvalidDataException">Tekst nije u očekivanom formatu ili profil nije ispravan.</exception>
    public static LoadProfile Read(TextReader reader)
    {
        string? header = reader.ReadLine();
        if (header is null || !string.Equals(header.Trim(), ExpectedHeader, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Profil: prvi red mora biti zaglavlje „{ExpectedHeader}\".");

        var samples = new List<LoadSample>();
        int lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;

            // Prazni redovi (npr. na kraju fajla) se preskaču.
            if (string.IsNullOrWhiteSpace(line))
                continue;

            samples.Add(ParseLine(line, lineNumber));
        }

        try
        {
            return new LoadProfile(samples);
        }
        catch (ArgumentException ex)
        {
            // Čitač sve greške prijavljuje istim tipom izuzetka, da bi ih prozor hvatao na jednom mestu.
            throw new InvalidDataException($"Profil nije ispravan: {ex.Message}", ex);
        }
    }

    private static LoadSample ParseLine(string line, int lineNumber)
    {
        string[] fields = line.Split(',');

        // Decimalni zarez („962,5") bi napravio treću kolonu; to se prijavljuje, a ne pogađa.
        if (fields.Length != 2)
            throw new InvalidDataException(
                $"Profil, red {lineNumber}: očekivane su 2 kolone, a ima ih {fields.Length}. " +
                "Brojevi moraju koristiti decimalnu tačku.");

        if (!DateTime.TryParse(fields[0].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime timestamp))
            throw new InvalidDataException($"Profil, red {lineNumber}: „{fields[0]}\" nije ispravno vreme (očekuje se npr. 2026-01-01T00:15:00).");

        // NumberStyles.Float: dozvoljeni su predznak, decimalna tačka i eksponent, ali ne i separator hiljada.
        if (!double.TryParse(fields[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double loadKw)
            || !double.IsFinite(loadKw))
            throw new InvalidDataException($"Profil, red {lineNumber}: „{fields[1]}\" nije ispravan broj.");

        return new LoadSample(timestamp, loadKw);
    }
}

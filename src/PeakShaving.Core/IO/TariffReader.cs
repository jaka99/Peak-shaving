using System.Globalization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.IO;

/// <summary>
/// Čita tarifni profil iz CSV fajla sa zaglavljem „hour,price_rsd_per_kwh": tačno 24 reda, za sate
/// 0–23, sa cenom energije iz mreže [din/kWh]. Brojevi se čitaju sa decimalnom tačkom (InvariantCulture).
/// Rezultat ide u PriceParameters.HourlyEnergyPricesRsdPerKwh. Koristi ga App pri učitavanju tarife.
/// </summary>
public static class TariffReader
{
    private const string ExpectedHeader = "hour,price_rsd_per_kwh";

    /// <exception cref="InvalidDataException">Fajl nije u očekivanom formatu.</exception>
    public static IReadOnlyList<double> ReadFromFile(string path)
    {
        using var reader = new StreamReader(path);
        return Read(reader);
    }

    /// <exception cref="InvalidDataException">Tekst nije u očekivanom formatu.</exception>
    public static IReadOnlyList<double> Read(TextReader reader)
    {
        string? header = reader.ReadLine();
        if (header is null || !string.Equals(header.Trim(), ExpectedHeader, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Tarifa: prvi red mora biti zaglavlje „{ExpectedHeader}\".");

        // null znači „sat još nije zadat"; tako se prepoznaju i sat koji nedostaje i sat zadat dva puta.
        var prices = new double?[PriceParameters.HoursPerDay];
        int lineNumber = 1;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
                continue;

            string[] fields = line.Split(',');
            if (fields.Length != 2)
                throw new InvalidDataException(
                    $"Tarifa, red {lineNumber}: očekivane su 2 kolone, a ima ih {fields.Length}. Brojevi moraju koristiti decimalnu tačku.");

            if (!int.TryParse(fields[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int hour)
                || hour >= PriceParameters.HoursPerDay)
                throw new InvalidDataException($"Tarifa, red {lineNumber}: „{fields[0]}\" nije sat od 0 do 23.");

            if (!double.TryParse(fields[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double price)
                || !double.IsFinite(price) || price < 0)
                throw new InvalidDataException($"Tarifa, red {lineNumber}: „{fields[1]}\" nije ispravna nenegativna cena.");

            if (prices[hour] is not null)
                throw new InvalidDataException($"Tarifa, red {lineNumber}: sat {hour} je već zadat.");

            prices[hour] = price;
        }

        var missing = Enumerable.Range(0, PriceParameters.HoursPerDay).Where(h => prices[h] is null).ToList();
        if (missing.Count > 0)
            throw new InvalidDataException($"Tarifa: nedostaju cene za sate {string.Join(", ", missing)}.");

        return prices.Select(p => p!.Value).ToArray();
    }
}

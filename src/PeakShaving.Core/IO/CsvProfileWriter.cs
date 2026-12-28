using System.Globalization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.IO;

/// <summary>
/// Upisuje profil opterećenja u CSV fajl u istom formatu koji čita CsvProfileReader
/// („timestamp,load_kw", decimalna tačka). Koristi ga alat tools/PeakShaving.DataGenerator.
/// </summary>
public static class CsvProfileWriter
{
    public static void WriteToFile(LoadProfile profile, string path)
    {
        using var writer = new StreamWriter(path);
        Write(profile, writer);
    }

    public static void Write(LoadProfile profile, TextWriter writer)
    {
        writer.WriteLine("timestamp,load_kw");
        foreach (var sample in profile.Samples)
        {
            // „s" je format 2026-03-02T00:15:00; „R" je najkraći zapis broja koji se pročita kao isti broj.
            // InvariantCulture: decimalna tačka i kada Windows koristi decimalni zarez.
            writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{sample.Timestamp:s},{sample.LoadKw:R}"));
        }
    }
}

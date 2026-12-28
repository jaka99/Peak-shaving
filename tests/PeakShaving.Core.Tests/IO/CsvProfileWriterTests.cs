using System.Globalization;
using PeakShaving.Core.IO;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.IO;

/// <summary>
/// Testovi upisa profila u CSV: format mora biti tačno onaj koji CsvProfileReader čita,
/// pa upis i ponovno čitanje moraju dati isti profil.
/// </summary>
public class CsvProfileWriterTests
{
    private static readonly LoadProfile Profile = new(
    [
        new LoadSample(new DateTime(2026, 3, 2, 0, 0, 0), 1000.0),
        new LoadSample(new DateTime(2026, 3, 2, 0, 15, 0), 1012.345),
        new LoadSample(new DateTime(2026, 3, 2, 0, 30, 0), 987.5),
    ]);

    private static string Write(LoadProfile profile)
    {
        using var writer = new StringWriter();
        CsvProfileWriter.Write(profile, writer);
        return writer.ToString();
    }

    [Fact]
    public void Write_ProducesHeaderAndOneLinePerSample()
    {
        string[] lines = Write(Profile).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(
        [
            "timestamp,load_kw",
            "2026-03-02T00:00:00,1000",
            "2026-03-02T00:15:00,1012.345",
            "2026-03-02T00:30:00,987.5",
        ], lines);
    }

    [Fact]
    public void WriteThenRead_GivesSameProfile()
    {
        var read = CsvProfileReader.Read(new StringReader(Write(Profile)));

        Assert.Equal(Profile.Samples, read.Samples);
    }

    [Fact]
    public void Write_WithSerbianCulture_UsesDecimalPoint()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sr-Latn-RS");

            Assert.Contains("1012.345", Write(Profile));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}

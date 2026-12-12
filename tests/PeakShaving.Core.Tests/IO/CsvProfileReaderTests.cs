using System.Globalization;
using PeakShaving.Core.IO;

namespace PeakShaving.Core.Tests.IO;

/// <summary>
/// Testovi čitanja profila opterećenja iz CSV-a. Najvažniji je test sa srpskom kulturom:
/// fajl uvek koristi decimalnu tačku, pa rezultat ne sme da zavisi od podešavanja Windowsa.
/// </summary>
public class CsvProfileReaderTests
{
    private const string ThreeRows =
        """
        timestamp,load_kw
        2026-01-01T00:00:00,950.0
        2026-01-01T00:15:00,962.5
        2026-01-01T00:30:00,1010.25
        """;

    [Fact]
    public void Read_ThreeRows_LoadsExactValues()
    {
        var profile = CsvProfileReader.Read(new StringReader(ThreeRows));

        AssertThreeRows(profile);
    }

    [Fact]
    public void Read_ThreeRows_WithSerbianCulture_LoadsExactValues()
    {
        // U srpskoj kulturi decimalni separator je zarez, pa bi "962.5" pročitano tom
        // kulturom dalo 9625 ili grešku. Čitač mora da koristi InvariantCulture.
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sr-Latn-RS");
            Assert.Equal(",", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);

            var profile = CsvProfileReader.Read(new StringReader(ThreeRows));

            AssertThreeRows(profile);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private static void AssertThreeRows(Core.Models.LoadProfile profile)
    {
        Assert.Equal(3, profile.Samples.Count);

        Assert.Equal(new DateTime(2026, 1, 1, 0, 0, 0), profile.Samples[0].Timestamp);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 15, 0), profile.Samples[1].Timestamp);
        Assert.Equal(new DateTime(2026, 1, 1, 0, 30, 0), profile.Samples[2].Timestamp);

        Assert.Equal(950.0, profile.Samples[0].LoadKw);
        Assert.Equal(962.5, profile.Samples[1].LoadKw);
        Assert.Equal(1010.25, profile.Samples[2].LoadKw);

        // Korak 15 min = 0,25 h.
        Assert.Equal(0.25, profile.TimeStepHours, precision: 12);
    }

    [Fact]
    public void Read_OneMinuteResolution_IsAccepted()
    {
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950
            2026-01-01T00:01:00,951
            2026-01-01T00:02:00,952
            """;

        var profile = CsvProfileReader.Read(new StringReader(csv));

        // 1 min = 1/60 h
        Assert.Equal(1.0 / 60.0, profile.TimeStepHours, precision: 12);
    }

    [Fact]
    public void Read_DecimalComma_IsRejectedWithLineNumber()
    {
        // "962,5" se deli na tri kolone; to mora biti greška, a ne tiho pogrešan broj.
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950.0
            2026-01-01T00:15:00,962,5
            """;

        var exception = Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
        Assert.Contains("red 3", exception.Message);
    }

    [Fact]
    public void Read_InvalidNumber_IsRejectedWithLineNumber()
    {
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950.0
            2026-01-01T00:15:00,abc
            """;

        var exception = Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
        Assert.Contains("red 3", exception.Message);
    }

    [Fact]
    public void Read_WrongHeader_IsRejected()
    {
        const string csv =
            """
            vreme,snaga
            2026-01-01T00:00:00,950.0
            2026-01-01T00:15:00,960.0
            """;

        Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
    }

    [Fact]
    public void Read_UnevenTimeStep_IsRejected()
    {
        // Korak 15 min pa 30 min: petnaestominutni proseci u fazi 4 ne bi bili tačni.
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950.0
            2026-01-01T00:15:00,960.0
            2026-01-01T00:45:00,970.0
            """;

        Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
    }

    [Fact]
    public void Read_StepThatDoesNotDivide15Minutes_IsRejected()
    {
        // Korak 10 min: 15 min nije celobrojni umnožak od 10 min.
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950.0
            2026-01-01T00:10:00,960.0
            2026-01-01T00:20:00,970.0
            """;

        Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
    }

    [Fact]
    public void Read_NegativeLoad_IsRejected()
    {
        const string csv =
            """
            timestamp,load_kw
            2026-01-01T00:00:00,950.0
            2026-01-01T00:15:00,-5.0
            """;

        Assert.Throws<InvalidDataException>(() => CsvProfileReader.Read(new StringReader(csv)));
    }
}

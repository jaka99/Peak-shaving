using System.Globalization;
using System.Text;
using PeakShaving.Core.IO;

namespace PeakShaving.Core.Tests.IO;

/// <summary>
/// Testovi čitanja tarifnog profila: 24 cene energije, po jedna za svaki sat u danu.
/// </summary>
public class TariffReaderTests
{
    // Tarifa: 8,5 din/kWh od 0 do 6 h, 18,25 din/kWh od 7 do 23 h.
    private static string ValidTariff(Func<int, string>? priceForHour = null)
    {
        var text = new StringBuilder("hour,price_rsd_per_kwh\n");
        for (int hour = 0; hour < 24; hour++)
            text.Append($"{hour},{priceForHour?.Invoke(hour) ?? (hour < 7 ? "8.5" : "18.25")}\n");
        return text.ToString();
    }

    [Fact]
    public void Read_24Hours_LoadsPricesByHour()
    {
        var prices = TariffReader.Read(new StringReader(ValidTariff()));

        Assert.Equal(24, prices.Count);
        Assert.Equal(8.5, prices[0]);
        Assert.Equal(8.5, prices[6]);
        Assert.Equal(18.25, prices[7]);
        Assert.Equal(18.25, prices[23]);
    }

    [Fact]
    public void Read_WithSerbianCulture_UsesDecimalPoint()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("sr-Latn-RS");

            var prices = TariffReader.Read(new StringReader(ValidTariff()));

            Assert.Equal(18.25, prices[7]);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Read_MissingHour_IsRejected()
    {
        string csv = string.Join("\n", ValidTariff().Split('\n').Where(line => !line.StartsWith("13,")));

        var exception = Assert.Throws<InvalidDataException>(() => TariffReader.Read(new StringReader(csv)));
        Assert.Contains("13", exception.Message);
    }

    [Fact]
    public void Read_DuplicateHour_IsRejected()
    {
        string csv = ValidTariff() + "5,9.0\n";

        Assert.Throws<InvalidDataException>(() => TariffReader.Read(new StringReader(csv)));
    }

    [Fact]
    public void Read_InvalidPrice_IsRejectedWithLineNumber()
    {
        // Sat 3 je u 5. redu fajla (posle zaglavlja i sati 0, 1, 2).
        string csv = ValidTariff(hour => hour == 3 ? "abc" : "10.0");

        var exception = Assert.Throws<InvalidDataException>(() => TariffReader.Read(new StringReader(csv)));
        Assert.Contains("red 5", exception.Message);
    }

    [Fact]
    public void Read_NegativePrice_IsRejected()
    {
        string csv = ValidTariff(hour => hour == 3 ? "-1.0" : "10.0");

        Assert.Throws<InvalidDataException>(() => TariffReader.Read(new StringReader(csv)));
    }
}

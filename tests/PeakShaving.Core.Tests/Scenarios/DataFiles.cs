using PeakShaving.Core.IO;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.Scenarios;

/// <summary>
/// Putanje do fajlova iz foldera data/. Fajlovi se pri buildu kopiraju uz testove
/// (vidi PeakShaving.Core.Tests.csproj), pa testovi proveravaju baš ono što učitava i aplikacija.
/// </summary>
internal static class DataFiles
{
    public static string Path(params string[] parts) =>
        System.IO.Path.Combine([AppContext.BaseDirectory, "data", .. parts]);

    public static NetworkModel Network() => NetworkReader.ReadFromFile(Path("network.json"));

    public static Scenario Scenario(string fileName) => ScenarioReader.ReadFromFile(Path("scenarios", fileName));
}

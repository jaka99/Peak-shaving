// Alat koji pravi profile opterećenja za scenarije i upisuje ih u data/profiles/.
// Pokretanje (iz foldera rad):   dotnet run --project tools/PeakShaving.DataGenerator
// Ili u Visual Studiju: desni klik na projekat → Set as Startup Project → Start.
//
// Svi profili imaju fiksan seed, pa svako pokretanje daje iste fajlove. Ako se ovde nešto promeni,
// alat se pokrene ponovo, a testovi scenarija pokažu da li scenariji i dalje imaju očekivano ponašanje.

using PeakShaving.Core.IO;
using PeakShaving.Core.Profiles;

string dataDirectory = args.Length > 0 ? Path.GetFullPath(args[0]) : FindDataDirectory();
string profilesDirectory = Path.Combine(dataDirectory, "profiles");
Directory.CreateDirectory(profilesDirectory);

// Profili počinju u ponedeljak 2. 3. 2026. u ponoć.
var monday = new DateTime(2026, 3, 2);

// Zajedničko za sve profile: AI data centar sa osnovnim opterećenjem 1000 kW, dnevnim ciklusom ±6 %
// (najveći u 15 h, zbog hlađenja) i šumom σ = 0,8 %.
var day = new ProfileGeneratorSettings
{
    Start = monday,
    Days = 1,
    BaseLoadKw = 1000,
    DailyAmplitude = 0.06,
    DailyPeakHour = 15,
    NoiseStdDev = 0.008,
};

var profiles = new Dictionary<string, ProfileGeneratorSettings>
{
    // Scenario 1: tipičan dan sa umerenim vrhom — +200 kW od 13:00, 1,5 h.
    ["typical-day.csv"] = day with
    {
        Seed = 101,
        Peaks = [new LoadPeak { Start = monday.AddHours(13), DurationHours = 1.5, ExtraPowerKw = 200 }],
    },

    // Scenariji 2 i 3: dan sa izraženim i dugim vrhom — +400 kW od 11:00, 4 h.
    ["long-peak-day.csv"] = day with
    {
        Seed = 102,
        Peaks = [new LoadPeak { Start = monday.AddHours(11), DurationHours = 4, ExtraPowerKw = 400 }],
    },

    // Scenariji 4 i 5: mesec dana (30 · 96 = 2880 tačaka), vikendom 5 % manje, nekoliko vrhova.
    // Utorak 17. 3. ima dva bliska vrha: drugi počinje 1 h posle kraja prvog.
    ["month.csv"] = day with
    {
        Days = 30,
        WeekendReduction = 0.05,
        Seed = 2026,
        Peaks =
        [
            new LoadPeak { Start = new DateTime(2026, 3, 5, 14, 0, 0), DurationHours = 1.0, ExtraPowerKw = 200 },
            new LoadPeak { Start = new DateTime(2026, 3, 11, 10, 0, 0), DurationHours = 2.0, ExtraPowerKw = 150 },
            new LoadPeak { Start = new DateTime(2026, 3, 17, 13, 0, 0), DurationHours = 1.5, ExtraPowerKw = 250 },
            new LoadPeak { Start = new DateTime(2026, 3, 17, 15, 30, 0), DurationHours = 1.5, ExtraPowerKw = 250 },
            new LoadPeak { Start = new DateTime(2026, 3, 25, 14, 0, 0), DurationHours = 1.0, ExtraPowerKw = 220 },
        ],
    },
};

foreach (var (fileName, settings) in profiles)
{
    var profile = LoadProfileGenerator.Generate(settings);
    string path = Path.Combine(profilesDirectory, fileName);
    CsvProfileWriter.WriteToFile(profile, path);
    Console.WriteLine($"{fileName}: {profile.Samples.Count} tačaka, najveće opterećenje {profile.Samples.Max(s => s.LoadKw):F1} kW → {path}");
}

// Folder data/ se traži idući naviše od foldera programa, dok se ne nađe PeakShaving.sln.
// Tako alat radi isto i iz Visual Studija (pokreće se iz bin/Debug/...) i iz komandne linije.
static string FindDataDirectory()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "PeakShaving.sln")))
            return Path.Combine(directory.FullName, "data");
    }
    throw new DirectoryNotFoundException("Nije pronađen folder sa PeakShaving.sln; zadaj putanju do foldera data kao argument.");
}

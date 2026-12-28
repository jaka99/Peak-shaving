using PeakShaving.Core.Models;

namespace PeakShaving.Core.Profiles;

/// <summary>
/// Pravi sintetički profil opterećenja AI data centra: osnovno opterećenje, dnevni ciklus,
/// nedeljni ciklus, šum i ubačeni vrhovi. Šum se pravi iz System.Random sa fiksnim seed-om,
/// pa isti seed uvek daje isti profil i rezultati se mogu ponoviti.
/// Koristi ga alat tools/PeakShaving.DataGenerator, koji pravi CSV fajlove za scenarije.
/// </summary>
public static class LoadProfileGenerator
{
    /// <exception cref="ArgumentException">Podešavanja nisu ispravna.</exception>
    public static LoadProfile Generate(ProfileGeneratorSettings settings)
    {
        settings.Validate();

        // Random sa zadatim seed-om daje uvek isti niz brojeva; .NET namerno čuva isti algoritam
        // za Random sa seed-om, upravo da bi ovakvi rezultati mogli da se ponove.
        var random = new Random(settings.Seed);
        var step = TimeSpan.FromMinutes(settings.StepMinutes);
        int count = (int)(TimeSpan.FromDays(settings.Days) / step);

        var samples = new List<LoadSample>(count);
        for (int i = 0; i < count; i++)
        {
            DateTime time = settings.Start + i * step;
            samples.Add(new LoadSample(time, LoadAt(time, settings, random)));
        }
        return new LoadProfile(samples);
    }

    // P(t) = P_osnovno · (1 + A_dan · d(t) − R_vikend · w(t)) · (1 + σ · z) + Σ P_vrh
    //   P_osnovno [kW]  osnovno opterećenje — AI računari rade skoro neprekidno
    //   d(t) = cos(2π · (h − h_max) / 24)   dnevni ciklus, između −1 i 1, najveći u satu h_max;
    //                                      kod data centra ga uglavnom pravi hlađenje, koje prati spoljnu temperaturu
    //   w(t) = 1 subotom i nedeljom, inače 0   nedeljni ciklus (vikendom manje poslova)
    //   z    slučajan broj iz normalne raspodele N(0, 1);  σ = udeo šuma
    //   P_vrh [kW]  dodatna snaga ubačenih vrhova koji traju u trenutku t
    private static double LoadAt(DateTime time, ProfileGeneratorSettings s, Random random)
    {
        double hour = time.TimeOfDay.TotalHours;
        double daily = Math.Cos(2 * Math.PI * (hour - s.DailyPeakHour) / 24);
        double weekend = time.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 1 : 0;

        double loadKw = s.BaseLoadKw * (1 + s.DailyAmplitude * daily - s.WeekendReduction * weekend);

        // Šum se množi sa opterećenjem: odstupanje je srazmerno trenutnoj snazi.
        // Slučajni broj se izvlači samo kad šuma ima, da bi profil bez šuma bio tačan, bez ikakvog računa sa slučajnim brojevima.
        if (s.NoiseStdDev > 0)
            loadKw *= 1 + s.NoiseStdDev * NextStandardNormal(random);

        // Vrh traje u intervalu [početak, početak + trajanje): uzorak u trenutku kraja mu više ne pripada.
        foreach (var peak in s.Peaks)
        {
            if (time >= peak.Start && time < peak.Start.AddHours(peak.DurationHours))
                loadKw += peak.ExtraPowerKw;
        }

        // Opterećenje ne može biti negativno; zaokružuje se na 1 W (0,001 kW), kao rezolucija brojila,
        // da bi CSV fajl bio čitljiv.
        return Math.Round(Math.Max(0, loadKw), 3);
    }

    // Box–Mullerova transformacija: od dva ravnomerno raspodeljena broja u1, u2 iz (0, 1] pravi broj
    // iz normalne raspodele N(0, 1):  z = √(−2 · ln u1) · cos(2π · u2)
    // 1 − NextDouble() daje broj iz (0, 1], pa ln u1 nikad nije ln 0.
    private static double NextStandardNormal(Random random)
    {
        double u1 = 1.0 - random.NextDouble();
        double u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }
}

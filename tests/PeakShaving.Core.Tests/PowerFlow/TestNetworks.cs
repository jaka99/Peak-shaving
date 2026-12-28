using PeakShaving.Core.Models;

namespace PeakShaving.Core.Tests.PowerFlow;

/// <summary>
/// Mreže za testove tokova snaga, napravljene direktno u kodu. Dvočvorna mreža je ručni
/// primer tokova snaga; primer mreže ima topologiju iz data/network.json, sa jednostavnijim vodovima.
/// </summary>
internal static class TestNetworks
{
    /// <summary>Koren 0 i čvor 1, vod 0–1 sa zadatim R i X; svo opterećenje je u čvoru 1.</summary>
    public static NetworkModel TwoNode(double resistanceOhm = 1.0, double reactanceOhm = 2.0) => new(
        rootVoltageKv: 10.0,
        nodes:
        [
            new Node { Id = 0, Name = "Napojna tačka" },
            new Node { Id = 1, Name = "Potrošač", LoadShare = 1.0, HasBattery = true, HasGenerator = true },
        ],
        branches: [new Branch { FromNodeId = 0, ToNodeId = 1, ResistanceOhm = resistanceOhm, ReactanceOhm = reactanceOhm }]);

    // 0 napojna tačka
    // └── 1 glavna sabirnica (baterija + agregat)
    //     ├── 2 serverska hala A     35 %
    //     ├── 3 serverska hala B     30 %
    //     │   └── 5 pomoćna potrošnja 10 %
    //     └── 4 rashladni sistem     25 %
    public static NetworkModel Example(bool withImpedances = true)
    {
        double r01 = withImpedances ? 0.05 : 0, x01 = withImpedances ? 0.15 : 0;
        double r = withImpedances ? 0.40 : 0, x = withImpedances ? 0.30 : 0;

        return new NetworkModel(
            rootVoltageKv: 10.0,
            nodes:
            [
                new Node { Id = 0, Name = "Napojna tačka" },
                new Node { Id = 1, Name = "Glavna sabirnica", HasBattery = true, HasGenerator = true },
                new Node { Id = 2, Name = "Serverska hala A", LoadShare = 0.35, PowerFactor = 0.95 },
                new Node { Id = 3, Name = "Serverska hala B", LoadShare = 0.30, PowerFactor = 0.95 },
                new Node { Id = 4, Name = "Rashladni sistem", LoadShare = 0.25, PowerFactor = 0.85 },
                new Node { Id = 5, Name = "Pomoćna potrošnja", LoadShare = 0.10, PowerFactor = 0.90 },
            ],
            branches:
            [
                new Branch { FromNodeId = 0, ToNodeId = 1, ResistanceOhm = r01, ReactanceOhm = x01 },
                new Branch { FromNodeId = 1, ToNodeId = 2, ResistanceOhm = r, ReactanceOhm = x },
                new Branch { FromNodeId = 1, ToNodeId = 3, ResistanceOhm = r, ReactanceOhm = x },
                new Branch { FromNodeId = 1, ToNodeId = 4, ResistanceOhm = r, ReactanceOhm = x },
                new Branch { FromNodeId = 3, ToNodeId = 5, ResistanceOhm = r, ReactanceOhm = x },
            ]);
    }
}

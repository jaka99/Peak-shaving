using System.Text.Json;
using System.Text.Json.Serialization;
using PeakShaving.Core.Models;

namespace PeakShaving.Core.IO;

/// <summary>
/// Čita model mreže iz JSON fajla. U fajlu su parametri voda zapisani uz čvor u koji vod ulazi
/// (parentId, resistanceOhm, reactanceOhm), a čitač od njih pravi zasebne vodove (Branch).
/// Proveru ispravnosti mreže radi NetworkModel; čitač proverava samo da su sva polja tu.
/// Koristi ga App pri učitavanju mreže.
/// </summary>
public static class NetworkReader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        // Polje sa slovnom greškom (npr. „resistanceOhms") prijavljuje se kao greška,
        // umesto da se tiho zanemari i zameni podrazumevanom vrednošću.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    /// <exception cref="InvalidDataException">JSON nije ispravan ili mreža nije ispravna.</exception>
    public static NetworkModel ReadFromFile(string path)
    {
        using var reader = new StreamReader(path);
        return Read(reader);
    }

    /// <exception cref="InvalidDataException">JSON nije ispravan ili mreža nije ispravna.</exception>
    public static NetworkModel Read(TextReader reader)
    {
        NetworkFile? file;
        try
        {
            // System.Text.Json brojeve uvek čita sa decimalnom tačkom, nezavisno od kulture.
            file = JsonSerializer.Deserialize<NetworkFile>(reader.ReadToEnd(), Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Mreža: neispravan JSON — {ex.Message}", ex);
        }

        if (file?.RootVoltageKv is not { } rootVoltageKv)
            throw new InvalidDataException("Mreža: nedostaje rootVoltageKv.");
        if (file.Nodes is null || file.Nodes.Count == 0)
            throw new InvalidDataException("Mreža: nedostaje spisak čvorova (nodes).");

        var nodes = new List<Node>();
        var branches = new List<Branch>();
        foreach (var dto in file.Nodes)
        {
            var (node, branch) = Convert(dto);
            nodes.Add(node);
            if (branch is not null)
                branches.Add(branch);
        }

        try
        {
            return new NetworkModel(rootVoltageKv, nodes, branches);
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException($"Mreža nije ispravna: {ex.Message}", ex);
        }
    }

    private static (Node Node, Branch? Branch) Convert(NodeDto dto)
    {
        if (dto.Id is not { } id)
            throw new InvalidDataException("Mreža: jedan od čvorova nema id.");

        // Koren nema roditelja, pa ni vod, ni opterećenje; za njega su ostala polja opciona.
        if (dto.ParentId is not { } parentId)
        {
            var root = new Node
            {
                Id = id,
                Name = dto.Name ?? $"Čvor {id}",
                LoadShare = dto.LoadShare ?? 0.0,
                PowerFactor = dto.PowerFactor ?? 1.0,
                HasBattery = dto.HasBattery ?? false,
                HasGenerator = dto.HasGenerator ?? false,
            };
            return (root, null);
        }

        // Za ostale čvorove sve vrednosti moraju biti zadate: zaboravljena otpornost ne sme tiho postati 0 Ω.
        var node = new Node
        {
            Id = id,
            Name = dto.Name ?? $"Čvor {id}",
            LoadShare = Required(dto.LoadShare, id, "loadShare"),
            PowerFactor = Required(dto.PowerFactor, id, "powerFactor"),
            HasBattery = dto.HasBattery ?? false,
            HasGenerator = dto.HasGenerator ?? false,
        };
        var branch = new Branch
        {
            FromNodeId = parentId,
            ToNodeId = id,
            ResistanceOhm = Required(dto.ResistanceOhm, id, "resistanceOhm"),
            ReactanceOhm = Required(dto.ReactanceOhm, id, "reactanceOhm"),
        };
        return (node, branch);
    }

    private static double Required(double? value, int nodeId, string fieldName) =>
        value ?? throw new InvalidDataException($"Mreža, čvor {nodeId}: nedostaje {fieldName}.");

    // Klase koje tačno odgovaraju obliku JSON fajla. Sva polja su nullable (mogu biti null),
    // da bi se razlikovalo „polje nije zadato" od „polje je 0".
    private sealed class NetworkFile
    {
        public double? RootVoltageKv { get; set; }
        public List<NodeDto>? Nodes { get; set; }
    }

    private sealed class NodeDto
    {
        public int? Id { get; set; }
        public string? Name { get; set; }
        public int? ParentId { get; set; }
        public double? ResistanceOhm { get; set; }
        public double? ReactanceOhm { get; set; }
        public double? LoadShare { get; set; }
        public double? PowerFactor { get; set; }
        public bool? HasBattery { get; set; }
        public bool? HasGenerator { get; set; }
    }
}

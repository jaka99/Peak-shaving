namespace PeakShaving.Core.Models;

/// <summary>
/// Čvor radijalne mreže: napojna tačka (koren), sabirnica ili mesto potrošnje.
/// Čuva udeo ukupnog opterećenja koji je u ovom čvoru, faktor snage i oznaku da li su
/// ovde baterija i agregat. Veza sa roditeljem nije ovde, nego u vodu (Branch).
/// Koriste ga NetworkModel, NetworkReader i proračun tokova snaga (faza 2).
/// </summary>
public sealed record Node
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Udeo ukupnog opterećenja iz profila koji je u ovom čvoru (0–1, bez jedinice).</summary>
    public double LoadShare { get; init; }

    /// <summary>Faktor snage opterećenja cos φ (0–1]. 1 znači čisto aktivno opterećenje.</summary>
    public double PowerFactor { get; init; } = 1.0;

    public bool HasBattery { get; init; }

    public bool HasGenerator { get; init; }

    // Reaktivna snaga opterećenja: Q = P · tan(arccos(cos φ))
    // P [kW], Q [kvar], cos φ bez jedinice. Ovo svojstvo je tan φ, pa je Q = P · ReactivePowerFactor.
    public double ReactivePowerFactor => Math.Tan(Math.Acos(PowerFactor));
}

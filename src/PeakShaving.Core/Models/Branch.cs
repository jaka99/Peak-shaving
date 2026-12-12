namespace PeakShaving.Core.Models;

/// <summary>
/// Vod radijalne mreže, od roditeljskog čvora (bliže korenu) ka čvoru-detetu.
/// Opisan je rezistansom R i reaktansom X, koje određuju gubitke i pad napona.
/// U radijalnoj mreži u svaki čvor osim korena ulazi tačno jedan vod, pa vod
/// istovremeno zapisuje i ko je čiji roditelj. Koriste ga NetworkModel i tokovi snaga.
/// </summary>
public sealed record Branch
{
    /// <summary>Čvor na početku voda (roditelj, bliže korenu).</summary>
    public required int FromNodeId { get; init; }

    /// <summary>Čvor na kraju voda (dete, dalje od korena).</summary>
    public required int ToNodeId { get; init; }

    public required double ResistanceOhm { get; init; }

    public required double ReactanceOhm { get; init; }
}

namespace PeakShaving.Core.Models;

/// <summary>
/// Tok snage kroz jedan vod, kao rezultat proračuna tokova snaga. „Početak" je kraj voda
/// bliži korenu (tu snaga ulazi u vod), a „kraj" je kod čvora-deteta (tu snaga izlazi).
/// Razlika između njih su gubici u vodu. Deo je PowerFlowResult.
/// </summary>
public sealed record BranchFlow
{
    public required int FromNodeId { get; init; }

    public required int ToNodeId { get; init; }

    /// <summary>P_početak [kW] — aktivna snaga koja ulazi u vod sa strane roditelja.</summary>
    public required double SendingActivePowerKw { get; init; }

    /// <summary>Q_početak [kvar] — reaktivna snaga koja ulazi u vod sa strane roditelja.</summary>
    public required double SendingReactivePowerKvar { get; init; }

    /// <summary>P_kraj [kW] — aktivna snaga koja izlazi iz voda u čvor-dete.</summary>
    public required double ReceivingActivePowerKw { get; init; }

    /// <summary>Q_kraj [kvar] — reaktivna snaga koja izlazi iz voda u čvor-dete.</summary>
    public required double ReceivingReactivePowerKvar { get; init; }

    /// <summary>ΔP [kW] — gubici aktivne snage u vodu.</summary>
    public required double ActiveLossKw { get; init; }

    /// <summary>ΔQ [kvar] — gubici reaktivne snage u vodu.</summary>
    public required double ReactiveLossKvar { get; init; }
}

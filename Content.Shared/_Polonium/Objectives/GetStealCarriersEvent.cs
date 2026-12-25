namespace Content.Shared._Polonium.Objectives;

/// <summary>
/// Raised on a steal objective to find out whose belongings count for it.
/// Without an answer it is only the body of the mind that has the objective.
/// </summary>
[ByRefEvent]
public record struct GetStealCarriersEvent(EntityUid MindId, List<EntityUid>? Carriers = null);

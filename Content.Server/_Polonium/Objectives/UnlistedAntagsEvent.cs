namespace Content.Server._Polonium.Objectives;

/// <summary>
/// Raised before the summary of the round is written, so that antagonists no game rule lists can be added.
/// The summaries are grouped by agent name and then by the text put above the group.
/// </summary>
[ByRefEvent]
public record struct UnlistedAntagsEvent(
    HashSet<EntityUid> Listed,
    Dictionary<string, Dictionary<string, List<(EntityUid, string)>>> Summaries);

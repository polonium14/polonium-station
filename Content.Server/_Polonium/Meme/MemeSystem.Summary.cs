using Content.Server._Polonium.Objectives;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    /// <summary>
    /// Everyone who has played an anomaly this round, with its name. The anomaly itself may be gone by the end.
    /// </summary>
    private readonly Dictionary<EntityUid, string> _played = new();

    private void OnUnlistedAntags(ref UnlistedAntagsEvent args)
    {
        var agent = Loc.GetString("meme-round-end-agent-name");
        foreach (var (mind, name) in _played)
        {
            // One put on the map by an admin has no game rule to list it.
            if (TerminatingOrDeleted(mind) || !args.Listed.Add(mind))
                continue;

            if (!args.Summaries.TryGetValue(agent, out var groups))
                args.Summaries[agent] = groups = new Dictionary<string, List<(EntityUid, string)>>();

            if (!groups.TryGetValue(string.Empty, out var minds))
                groups[string.Empty] = minds = new List<(EntityUid, string)>();

            minds.Add((mind, name));
        }
    }
}

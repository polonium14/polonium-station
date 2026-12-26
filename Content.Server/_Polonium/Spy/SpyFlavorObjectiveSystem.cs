using System.Linq;
using Content.Shared.Objectives.Components;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Spy;

public sealed partial class SpyFlavorObjectiveSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;

    [SubscribeLocalEvent]
    private void OnAfterAssign(Entity<SpyFlavorObjectiveComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        // Two objectives with the same sentence would look like a bug.
        var taken = args.Mind.Objectives.Select(objective => Name(objective)).ToHashSet();
        var titles = ProtoMan.Index(ent.Comp.Titles).Values.ToList();
        _random.Shuffle(titles);

        foreach (var titleId in titles)
        {
            var parts = ent.Comp.Parts
                .Select(part => (part.Key, (object) _random.Pick(ProtoMan.Index(part.Value))))
                .ToArray();
            var title = Loc.GetString(titleId, parts);
            if (taken.Contains(title))
                continue;

            _metaData.SetEntityName(ent, title, args.Meta);
            return;
        }
    }
}

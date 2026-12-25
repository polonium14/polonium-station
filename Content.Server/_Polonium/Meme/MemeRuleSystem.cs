using System.Linq;
using Content.Server.Antag;
using Content.Server.GameTicking;
using Content.Server.Objectives;
using Content.Shared.Antag;
using Robust.Server.GameObjects;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeRuleSystem : EntitySystem
{
    [Dependency] private ServerAntagSelectionSystem _antag = default!;
    [Dependency] private ServerGameTicker _ticker = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MemeRuleComponent, AntagSelectLocationEvent>(OnSelectLocation);
        SubscribeLocalEvent<MemeRuleComponent, ObjectivesTextGetInfoEvent>(OnGetObjectivesText, after: [typeof(ServerAntagSelectionSystem)]);
    }

    /// <summary>
    /// Has the summary of the round list a ghost who took the anomaly over.
    /// </summary>
    public void AddHeir(EntityUid previous, EntityUid heir, string name)
    {
        var query = EntityQueryEnumerator<MemeRuleComponent>();
        while (query.MoveNext(out var uid, out var rule))
        {
            if (_antag.GetAntagIdentities(uid).Concat(rule.Heirs).Any(known => known.Item1 == previous))
                rule.Heirs.Add((heir, name));
        }
    }

    private void OnSelectLocation(Entity<MemeRuleComponent> ent, ref AntagSelectLocationEvent args)
    {
        args.Coordinates.Add(_transform.ToMapCoordinates(_ticker.GetObserverSpawnPoint()));
    }

    private void OnGetObjectivesText(Entity<MemeRuleComponent> ent, ref ObjectivesTextGetInfoEvent args)
    {
        args.Minds.AddRange(ent.Comp.Heirs);
    }
}

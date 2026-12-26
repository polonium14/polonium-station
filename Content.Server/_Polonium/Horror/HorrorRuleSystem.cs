using System.Linq;
using Content.Server.Antag;
using Content.Server.Objectives;
using Content.Server.Station.Systems;
using Content.Server.StationEvents.Components;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Antag;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Roles;
using Robust.Server.GameObjects;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Horror;

public sealed partial class HorrorRuleSystem : GameRuleSystem<HorrorRuleComponent>
{
    [Dependency] private EldritchHorrorSystem _horror = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HorrorRuleComponent, AntagSelectLocationEvent>(OnSelectLocation);
        SubscribeLocalEvent<HorrorRuleComponent, ObjectivesTextGetInfoEvent>(OnGetObjectivesText, after: [typeof(ServerAntagSelectionSystem)]);
        SubscribeLocalEvent<HorrorBroodConditionComponent, ObjectiveGetProgressEvent>(OnBroodProgress);
        SubscribeLocalEvent<RoleAddedEvent>(OnRoleAdded);
    }

    protected override void Added(Entity<HorrorRuleComponent, GameRuleComponent> rule, ref GameRuleAddedEvent args)
    {
        base.Added(rule, ref args);

        // Picked once, because the location is asked for both by the ghost role spawner and by the taken role.
        var vents = _station.GetEntitiesWithComponentOnStation<VentCritterSpawnLocationComponent>(true);
        if (vents.Count > 0)
            rule.Comp1.Coords = Transform(_random.Pick(vents)).Coordinates;
        else if (_station.TryFindRandomTile(out _, out _, out _, out var coords))
            rule.Comp1.Coords = coords;
    }

    private void OnSelectLocation(Entity<HorrorRuleComponent> ent, ref AntagSelectLocationEvent args)
    {
        if (ent.Comp.Coords is { } coords)
            args.Coordinates.Add(_transform.ToMapCoordinates(coords));
    }

    /// <summary>
    /// A ghost role moves the mind in before it adds the role, so the objectives come with the role.
    /// </summary>
    private void OnRoleAdded(RoleAddedEvent args)
    {
        if (!HasComp<EldritchHorrorComponent>(args.Mind.OwnedEntity) || !_role.MindHasRole<HorrorRoleComponent>(args.MindId, out var role))
            return;

        foreach (var objective in role.Value.Comp2.Objectives)
        {
            if (!args.Mind.Objectives.Any(known => Prototype(known)?.ID == objective.Id))
                _mind.TryAddObjective(args.MindId, args.Mind, objective);
        }
    }

    private void OnBroodProgress(Entity<HorrorBroodConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = MathF.Min(1f, (float) (_horror.CountHorrors() + _horror.CountRipeEggs()) / ent.Comp.Required);
    }

    private void OnGetObjectivesText(Entity<HorrorRuleComponent> ent, ref ObjectivesTextGetInfoEvent args)
    {
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var uid, out var mind))
        {
            if (_role.MindHasRole<HorrorRoleComponent>(uid) && args.Minds.All(known => known.Item1 != uid))
                args.Minds.Add((uid, mind.CharacterName ?? Name(uid)));
        }
    }
}

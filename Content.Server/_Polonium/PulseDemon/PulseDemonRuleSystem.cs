using System.Linq;
using Content.Server.Antag;
using Content.Server.Chat.Managers;
using Content.Server.Objectives;
using Content.Server.Objectives.Systems;
using Content.Server.Power.NodeGroups;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Antag;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Mind;
using Content.Shared.NodeContainer;
using Content.Shared.Objectives.Components;
using Content.Shared.Power.Components;
using Content.Shared.Roles;
using Content.Shared.SubFloor;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._Polonium.PulseDemon;

public sealed partial class PulseDemonRuleSystem : GameRuleSystem<PulseDemonRuleComponent>
{
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private NumberObjectiveSystem _number = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedRoleSystem _role = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PulseDemonRuleComponent, AntagSelectLocationEvent>(OnSelectLocation);
        SubscribeLocalEvent<PulseDemonRuleComponent, ObjectivesTextGetInfoEvent>(OnGetObjectivesText, after: [typeof(ServerAntagSelectionSystem)]);
        SubscribeLocalEvent<PulseDemonHijackConditionComponent, ObjectiveGetProgressEvent>(OnHijackProgress);
        SubscribeLocalEvent<PulseDemonDrainConditionComponent, ObjectiveGetProgressEvent>(OnDrainProgress);
        SubscribeLocalEvent<RoleAddedEvent>(OnRoleAdded);
    }

    protected override void Added(Entity<PulseDemonRuleComponent, GameRuleComponent> rule, ref GameRuleAddedEvent args)
    {
        base.Added(rule, ref args);

        // Picked once, because the location is asked for both by the ghost role spawner and by the taken role.
        rule.Comp1.Coords = FindCable(rule.Comp1.MinSupply);
        if (rule.Comp1.Coords == null)
            Log.Warning("There is no powered cable on the station for a pulse demon to spawn in.");
    }

    protected override void ActiveTick(EntityUid uid, PulseDemonRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        // A rule can't end itself while it is still being added.
        if (component.Coords != null)
            return;

        _chatManager.SendAdminAlert(Loc.GetString("pulse-demon-admin-no-cable"));
        ForceEndSelf((uid, gameRule));
    }

    /// <summary>
    /// A random powered cable, if possible one that isn't covered by the floor.
    /// </summary>
    private EntityCoordinates? FindCable(float minSupply)
    {
        var open = new List<EntityUid>();
        var covered = new List<EntityUid>();
        foreach (var cable in _station.GetEntitiesWithComponentOnStation<CableComponent>(true))
        {
            if (!HasSupply(cable, minSupply))
                continue;

            if (TryComp<SubFloorHideComponent>(cable, out var hide) && hide.IsUnderCover)
                covered.Add(cable);
            else
                open.Add(cable);
        }

        var cables = open.Count > 0 ? open : covered;
        return cables.Count > 0 ? Transform(_random.Pick(cables)).Coordinates : null;
    }

    private bool HasSupply(EntityUid cable, float watts)
    {
        return TryComp<NodeContainerComponent>(cable, out var nodes)
            && nodes.Nodes.Values.Any(node => node.NodeGroup is IBasePowerNet net && PulseDemonSystem.HasSupply(net, watts));
    }

    private void OnSelectLocation(Entity<PulseDemonRuleComponent> ent, ref AntagSelectLocationEvent args)
    {
        if (ent.Comp.Coords is { } coords)
            args.Coordinates.Add(_transform.ToMapCoordinates(coords));
    }

    /// <summary>
    /// A ghost role moves the mind in before it adds the role, so the objectives come with the role.
    /// </summary>
    private void OnRoleAdded(RoleAddedEvent args)
    {
        if (!HasComp<PulseDemonComponent>(args.Mind.OwnedEntity) || !_role.MindHasRole<PulseDemonRoleComponent>(args.MindId, out var role))
            return;

        foreach (var objective in role.Value.Comp2.Objectives)
        {
            if (!args.Mind.Objectives.Any(known => Prototype(known)?.ID == objective.Id))
                _mind.TryAddObjective(args.MindId, args.Mind, objective);
        }
    }

    private void OnHijackProgress(Entity<PulseDemonHijackConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        args.Progress = GetProgress(ent, args.MindId, role => role.HijackedApcs);
    }

    private void OnDrainProgress(Entity<PulseDemonDrainConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        var unit = ent.Comp.Unit;
        args.Progress = GetProgress(ent, args.MindId, role => role.Drained / unit);
    }

    private float GetProgress(EntityUid objective, EntityUid mind, Func<PulseDemonRoleComponent, float> done)
    {
        var target = _number.GetTarget(objective);
        if (target <= 0)
            return 1f;

        return _role.MindHasRole<PulseDemonRoleComponent>(mind, out var role) ? MathF.Min(1f, done(role.Value.Comp2) / target) : 0f;
    }

    private void OnGetObjectivesText(Entity<PulseDemonRuleComponent> ent, ref ObjectivesTextGetInfoEvent args)
    {
        var query = EntityQueryEnumerator<MindComponent>();
        while (query.MoveNext(out var uid, out var mind))
        {
            if (_role.MindHasRole<PulseDemonRoleComponent>(uid) && args.Minds.All(known => known.Item1 != uid))
                args.Minds.Add((uid, mind.CharacterName ?? Name(uid)));
        }
    }
}

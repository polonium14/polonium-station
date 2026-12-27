using Content.Server.Chat.Managers;
using Content.Server.Power.EntitySystems;
using Content.Shared._Polonium.Xenobiology;
using Content.Shared.Access.Systems;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// Looking after slimes through a console: moving them, feeding them monkeys and giving them potions.
/// </summary>
public sealed partial class XenobiologyConsoleSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(0.5);

    private static readonly string[] Containers =
    [
        XenobiologyConsoleComponent.SlimeContainer,
        XenobiologyConsoleComponent.CubeContainer,
        XenobiologyConsoleComponent.PotionContainer,
    ];

    [Dependency] private AccessReaderSystem _access = default!;
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MonkeyRecyclerSystem _recycler = default!;
    [Dependency] private PowerReceiverSystem _power = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEyeSystem _eye = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMoverController _mover = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SlimePotionSystem _potion = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private TurfSystem _turf = default!;
    [Dependency] private XenobiologyStockSystem _stock = default!;
    [Dependency] private XenoSlimeLatchSystem _latch = default!;
    [Dependency] private XenoSlimeSystem _slime = default!;

    private readonly HashSet<Entity<XenoSlimeComponent>> _slimes = new();
    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();
    private readonly HashSet<Entity<MonkeyRecyclerComponent>> _recyclers = new();
    private TimeSpan _nextCheck;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<XenobiologyConsoleComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<XenobiologyConsoleComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<XenobiologyConsoleComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<XenobiologyConsoleComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<XenobiologyConsoleComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<XenobiologyConsoleComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<XenobiologyConsoleComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<XenobiologyConsoleComponent, EntityTerminatingEvent>(OnTerminating);

        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyGrabSlimeActionEvent>(OnGrabSlime);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyReleaseSlimeActionEvent>(OnReleaseSlime);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyPlaceMonkeyActionEvent>(OnPlaceMonkey);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyRecycleMonkeyActionEvent>(OnRecycleMonkey);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyScanSlimeActionEvent>(OnScanSlime);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyApplyPotionActionEvent>(OnApplyPotion);
        SubscribeLocalEvent<XenobiologyConsoleComponent, XenobiologyExitActionEvent>(OnExit);

        SubscribeLocalEvent<XenobiologyOperatorComponent, ComponentShutdown>(OnOperatorShutdown);
        SubscribeLocalEvent<XenobiologyOperatorComponent, PlayerDetachedEvent>(OnPlayerDetached);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextCheck)
            return;

        _nextCheck = _timing.CurTime + CheckInterval;
        var query = EntityQueryEnumerator<XenobiologyOperatorComponent>();
        while (query.MoveNext(out var uid, out var user))
        {
            if (TerminatingOrDeleted(user.Console)
                || !_power.IsPowered(user.Console)
                || !_blocker.CanInteract(uid, user.Console)
                || !_interaction.InRangeUnobstructed(uid, user.Console))
            {
                RemCompDeferred<XenobiologyOperatorComponent>(uid);
            }
        }
    }

    #region Console

    private void OnInit(Entity<XenobiologyConsoleComponent> ent, ref ComponentInit args)
    {
        _container.EnsureContainer<Container>(ent, XenobiologyConsoleComponent.SlimeContainer);
        _container.EnsureContainer<Container>(ent, XenobiologyConsoleComponent.CubeContainer);
        _container.EnsureContainer<Container>(ent, XenobiologyConsoleComponent.PotionContainer);
    }

    private void OnActivate(Entity<XenobiologyConsoleComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        var user = args.User;
        if (!_power.IsPowered(ent) || HasComp<XenobiologyOperatorComponent>(user))
            return;

        if (!_access.IsAllowed(user, ent))
        {
            _popup.PopupEntity(Loc.GetString("xenobiology-console-no-access"), ent, user);
            return;
        }

        if (ent.Comp.User is { } current && Exists(current))
        {
            _popup.PopupEntity(Loc.GetString("xenobiology-console-in-use"), ent, user);
            return;
        }

        StartOperating(ent, user);
    }

    private void StartOperating(Entity<XenobiologyConsoleComponent> ent, EntityUid user)
    {
        var eye = SpawnAtPosition(ent.Comp.EyePrototype, Transform(ent).Coordinates);
        var leash = EnsureComp<XenobiologyEyeComponent>(eye);
        leash.Origin = Transform(ent).Coordinates;
        leash.Range = ent.Comp.Range;
        Dirty(eye, leash);

        ent.Comp.User = user;
        var comp = EnsureComp<XenobiologyOperatorComponent>(user);
        comp.Eye = eye;
        comp.Console = ent;
        comp.MaxSlimes = ent.Comp.MaxSlimes;
        UpdateStock(ent);

        _eye.SetDrawFov(user, false);
        _eye.SetTarget(user, eye);
        _mover.SetRelay(user, eye);

        // The actions stay in the console between its users.
        for (var i = 0; i < ent.Comp.Actions.Count; i++)
        {
            EntityUid? action = i < ent.Comp.ActionEntities.Count ? ent.Comp.ActionEntities[i] : null;
            if (_actions.AddAction(user, ref action, ent.Comp.Actions[i], ent) && i >= ent.Comp.ActionEntities.Count)
                ent.Comp.ActionEntities.Add(action.Value);
        }
    }

    private void OnShutdown(Entity<XenobiologyConsoleComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.User is { } user && !TerminatingOrDeleted(user))
            RemComp<XenobiologyOperatorComponent>(user);
    }

    private void OnTerminating(Entity<XenobiologyConsoleComponent> ent, ref EntityTerminatingEvent args)
    {
        foreach (var id in Containers)
        {
            _stock.DropContents(_container.GetContainer(ent, id));
        }
    }

    private void OnOperatorShutdown(Entity<XenobiologyOperatorComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<XenobiologyConsoleComponent>(ent.Comp.Console, out var console) && console.User == ent.Owner)
        {
            console.User = null;
            foreach (var action in console.ActionEntities)
            {
                if (Exists(action))
                    _actions.RemoveAction(ent.Owner, action);
            }
        }

        if (!TerminatingOrDeleted(ent))
        {
            _eye.SetTarget(ent, null);
            _eye.SetDrawFov(ent, true);
        }

        QueueDel(ent.Comp.Eye);
    }

    private void OnPlayerDetached(Entity<XenobiologyOperatorComponent> ent, ref PlayerDetachedEvent args)
    {
        RemCompDeferred<XenobiologyOperatorComponent>(ent);
    }

    private void OnExit(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyExitActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        RemCompDeferred<XenobiologyOperatorComponent>(args.Performer);
    }

    #endregion

    #region Stock

    private void OnInteractUsing(Entity<XenobiologyConsoleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (HasComp<SlimeStatPotionComponent>(args.Used))
        {
            args.Handled = true;
            if (!TryStore(ent, XenobiologyConsoleComponent.PotionContainer, ent.Comp.MaxPotions, args.Used))
                _popup.PopupEntity(Loc.GetString("xenobiology-console-potions-full"), ent, args.User);
            return;
        }

        var tag = ent.Comp.CubeTag;
        var cubes = _container.GetContainer(ent, XenobiologyConsoleComponent.CubeContainer);
        if (!_stock.TryLoad(args.Used, cubes, ent.Comp.MaxCubes, item => _tag.HasTag(item, tag), out var stored))
            return;

        args.Handled = true;
        var message = stored == 0
            ? Loc.GetString("xenobiology-cubes-full")
            : Loc.GetString("xenobiology-cubes-stored", ("count", stored));
        _popup.PopupEntity(message, ent, args.User);
    }

    private bool TryStore(EntityUid console, string containerId, int max, EntityUid item)
    {
        var container = _container.GetContainer(console, containerId);
        return container.Count < max && _container.Insert(item, container);
    }

    private int CountStored(EntityUid console, string containerId)
    {
        return _container.GetContainer(console, containerId).Count;
    }

    private void OnInserted(Entity<XenobiologyConsoleComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdateStock(ent);
    }

    private void OnRemoved(Entity<XenobiologyConsoleComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == XenobiologyConsoleComponent.SlimeContainer && !TerminatingOrDeleted(args.Entity))
            _latch.SetThinking(args.Entity, true);

        UpdateStock(ent);
    }

    private void UpdateStock(Entity<XenobiologyConsoleComponent> ent)
    {
        if (TerminatingOrDeleted(ent)
            || ent.Comp.User is not { } user
            || !TryComp<XenobiologyOperatorComponent>(user, out var comp))
        {
            return;
        }

        comp.Slimes = CountStored(ent, XenobiologyConsoleComponent.SlimeContainer);
        comp.MonkeyCubes = CountStored(ent, XenobiologyConsoleComponent.CubeContainer);
        comp.Potions = CountStored(ent, XenobiologyConsoleComponent.PotionContainer);
        Dirty(user, comp);
    }

    private void OnExamined(Entity<XenobiologyConsoleComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString(
            "xenobiology-console-examine",
            ("slimes", CountStored(ent, XenobiologyConsoleComponent.SlimeContainer)),
            ("cubes", CountStored(ent, XenobiologyConsoleComponent.CubeContainer)),
            ("potions", CountStored(ent, XenobiologyConsoleComponent.PotionContainer))));
    }

    #endregion

    #region Actions

    private bool TryGetView(
        Entity<XenobiologyConsoleComponent> ent,
        EntityUid user,
        out Entity<TransformComponent> eye)
    {
        eye = default;
        if (ent.Comp.User != user
            || !_power.IsPowered(ent)
            || !TryComp<XenobiologyOperatorComponent>(user, out var comp)
            || !TryComp(comp.Eye, out TransformComponent? xform))
        {
            return false;
        }

        eye = (comp.Eye, xform);
        return true;
    }

    private void Notify(EntityUid eye, EntityUid user, string message)
    {
        _popup.PopupEntity(Loc.GetString(message), eye, user);
    }

    private Entity<XenoSlimeComponent>? FindSlime(Entity<XenobiologyConsoleComponent> ent, Entity<TransformComponent> eye)
    {
        _slimes.Clear();
        _lookup.GetEntitiesInRange(eye.Comp.Coordinates, ent.Comp.Reach, _slimes, LookupFlags.Uncontained);

        Entity<XenoSlimeComponent>? closest = null;
        var closestDistance = float.MaxValue;
        var origin = _transform.GetWorldPosition(eye.Comp);
        foreach (var slime in _slimes)
        {
            var distance = (_transform.GetWorldPosition(slime) - origin).LengthSquared();
            if (distance >= closestDistance || _mobState.IsDead(slime))
                continue;

            closest = slime;
            closestDistance = distance;
        }

        return closest;
    }

    private bool IsFreeFloor(EntityCoordinates coordinates)
    {
        return _turf.TryGetTileRef(coordinates, out var tile)
            && !_turf.IsSpace(tile.Value)
            && !_turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask);
    }

    private void OnGrabSlime(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyGrabSlimeActionEvent args)
    {
        if (args.Handled || !TryGetView(ent, args.Performer, out var eye))
            return;

        // Slimes with a will of their own cannot be put away.
        if (FindSlime(ent, eye) is not { } slime || HasComp<ActorComponent>(slime))
        {
            Notify(eye, args.Performer, "xenobiology-console-no-slime");
            return;
        }

        if (!TryStore(ent, XenobiologyConsoleComponent.SlimeContainer, ent.Comp.MaxSlimes, slime))
        {
            Notify(eye, args.Performer, "xenobiology-console-slimes-full");
            return;
        }

        args.Handled = true;
        _latch.SetThinking(slime, false);
        ShowTube(ent, eye, slime, true);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Performer):user} took {ToPrettyString(slime):target} with {ToPrettyString(ent):entity}");
    }

    private void OnReleaseSlime(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyReleaseSlimeActionEvent args)
    {
        if (args.Handled || !TryGetView(ent, args.Performer, out var eye))
            return;

        var container = _container.GetContainer(ent, XenobiologyConsoleComponent.SlimeContainer);
        if (container.Count == 0)
        {
            Notify(eye, args.Performer, "xenobiology-console-slimes-empty");
            return;
        }

        if (!IsFreeFloor(eye.Comp.Coordinates))
        {
            Notify(eye, args.Performer, "xenobiology-console-blocked");
            return;
        }

        var slime = container.ContainedEntities[0];
        if (!_container.Remove(slime, container, destination: eye.Comp.Coordinates))
            return;

        args.Handled = true;
        ShowTube(ent, eye, slime, false);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(args.Performer):user} released {ToPrettyString(slime):target} with {ToPrettyString(ent):entity} at {eye.Comp.Coordinates:coordinates}");
    }

    private void OnPlaceMonkey(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyPlaceMonkeyActionEvent args)
    {
        if (args.Handled || !TryGetView(ent, args.Performer, out var eye))
            return;

        var container = _container.GetContainer(ent, XenobiologyConsoleComponent.CubeContainer);
        if (container.Count == 0)
        {
            Notify(eye, args.Performer, "xenobiology-console-cubes-empty");
            return;
        }

        if (!IsFreeFloor(eye.Comp.Coordinates))
        {
            Notify(eye, args.Performer, "xenobiology-console-blocked");
            return;
        }

        args.Handled = true;
        var cube = container.ContainedEntities[0];
        _container.Remove(cube, container);
        QueueDel(cube);
        var monkey = SpawnAtPosition(ent.Comp.MonkeyPrototype, eye.Comp.Coordinates);
        ShowTube(ent, eye, monkey, false);
    }

    private void OnRecycleMonkey(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyRecycleMonkeyActionEvent args)
    {
        if (args.Handled || !TryGetView(ent, args.Performer, out var eye))
            return;

        if (FindRecycler(ent) is not { } recycler)
        {
            Notify(eye, args.Performer, "xenobiology-console-no-recycler");
            return;
        }

        _mobs.Clear();
        _lookup.GetEntitiesInRange(eye.Comp.Coordinates, ent.Comp.Reach, _mobs, LookupFlags.Uncontained);
        foreach (var mob in _mobs)
        {
            if (!_recycler.TryRecycle(recycler, mob, args.Performer, out var cube))
                continue;

            // Without room in the console the cube is left at the recycler.
            args.Handled = true;
            ShowTube(ent, eye, null, true);
            TryStore(ent, XenobiologyConsoleComponent.CubeContainer, ent.Comp.MaxCubes, cube.Value);
            return;
        }

        Notify(eye, args.Performer, "xenobiology-console-no-monkey");
    }

    private Entity<MonkeyRecyclerComponent>? FindRecycler(Entity<XenobiologyConsoleComponent> ent)
    {
        _recyclers.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.RecyclerRange, _recyclers);
        foreach (var recycler in _recyclers)
        {
            if (_recycler.IsWorking(recycler))
                return recycler;
        }

        return null;
    }

    private void OnScanSlime(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyScanSlimeActionEvent args)
    {
        if (args.Handled
            || !TryGetView(ent, args.Performer, out var eye)
            || !TryComp<ActorComponent>(args.Performer, out var actor))
        {
            return;
        }

        if (FindSlime(ent, eye) is not { } slime)
        {
            Notify(eye, args.Performer, "xenobiology-console-no-slime");
            return;
        }

        args.Handled = true;
        var state = _slime.GetScannerState(slime);
        var message = Loc.GetString(
            "xenobiology-console-scan",
            ("name", state.Name),
            ("breed", Loc.GetString(_prototype.Index(state.Breed).Name)),
            ("hunger", state.Hunger),
            ("goal", state.HungerGoal),
            ("mutation", (int) MathF.Round(state.MutationChance * 100f)),
            ("extracts", state.Extracts),
            ("population", state.Population),
            ("max", state.MaxPopulation));
        // Players can name slimes, so the text must not be read as markup.
        var wrapped = FormattedMessage.EscapeText(message);
        _chat.ChatMessageToOne(ChatChannel.Local, message, wrapped, ent, false, actor.PlayerSession.Channel);
    }

    private void OnApplyPotion(Entity<XenobiologyConsoleComponent> ent, ref XenobiologyApplyPotionActionEvent args)
    {
        if (args.Handled || !TryGetView(ent, args.Performer, out var eye))
            return;

        var container = _container.GetContainer(ent, XenobiologyConsoleComponent.PotionContainer);
        if (container.Count == 0)
        {
            Notify(eye, args.Performer, "xenobiology-console-potions-empty");
            return;
        }

        if (FindSlime(ent, eye) is not { } slime)
        {
            Notify(eye, args.Performer, "xenobiology-console-no-slime");
            return;
        }

        args.Handled = _potion.TryApply(container.ContainedEntities[^1], slime, args.Performer);
        if (args.Handled)
            ShowTube(ent, eye, null, false);
    }

    /// <summary>
    /// Shows a tube coming down from the ceiling for whatever the console has just moved.
    /// </summary>
    /// <param name="cargo">What to show in the tube, if it still exists.</param>
    /// <param name="sucking">Whether the cargo goes up or comes down.</param>
    private void ShowTube(
        Entity<XenobiologyConsoleComponent> ent,
        Entity<TransformComponent> eye,
        EntityUid? cargo,
        bool sucking)
    {
        var coordinates = eye.Comp.Coordinates;
        RaiseNetworkEvent(
            new XenobiologyTubeEvent(GetNetCoordinates(coordinates), GetNetEntity(cargo), sucking),
            Filter.Pvs(coordinates, entityMan: EntityManager));
        _audio.PlayPvs(sucking ? ent.Comp.TakeSound : ent.Comp.PutSound, coordinates);
    }

    #endregion
}

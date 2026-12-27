using System.Linq;
using Content.Server.Pinpointer;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Damage;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Random.Helpers;
using Content.Shared.Repairable;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    [Dependency] private ServerNavMapSystem _navMap = default!;
    [Dependency] private PullingSystem _pulling = default!;

    /// <summary>
    /// How many drones got each name this round.
    /// </summary>
    private readonly Dictionary<string, int> _nameCounts = new();

    private void InitializeDrones()
    {
        SubscribeLocalEvent<ExodroneComponent, MapInitEvent>(OnDroneMapInit);
        SubscribeLocalEvent<ExodroneComponent, ComponentShutdown>(OnDroneShutdown);
        SubscribeLocalEvent<ExodroneComponent, InteractUsingEvent>(OnDroneInteractUsing, after: [typeof(RepairableSystem)]);
        SubscribeLocalEvent<ExodroneComponent, GetVerbsEvent<AlternativeVerb>>(OnDroneGetVerbs);
        SubscribeLocalEvent<ExodroneComponent, ExaminedEvent>(OnDroneExamined);
        SubscribeLocalEvent<ExodroneComponent, EntInsertedIntoContainerMessage>((_, _, _) => _revision++);
        SubscribeLocalEvent<ExodroneComponent, EntRemovedFromContainerMessage>((_, _, _) => _revision++);

        SubscribeLocalEvent<ExodroneLauncherComponent, EntInsertedIntoContainerMessage>((uid, comp, _) => UpdateLauncher((uid, comp)));
        SubscribeLocalEvent<ExodroneLauncherComponent, EntRemovedFromContainerMessage>((uid, comp, _) => UpdateLauncher((uid, comp)));

        SubscribeLocalEvent<ExodroneFuelComponent, ExaminedEvent>(OnFuelExamined);
    }

    private void OnDroneMapInit(Entity<ExodroneComponent> ent, ref MapInitEvent args)
    {
        _container.EnsureContainer<Container>(ent, ExodroneComponent.CargoContainer);

        var name = _random.Pick(ProtoMan.Index(ent.Comp.Names));
        var count = _nameCounts[name] = _nameCounts.GetValueOrDefault(name) + 1;
        _meta.SetEntityName(ent, count == 1 ? name : $"{name} {count}");
        _revision++;
    }

    private void OnDroneShutdown(Entity<ExodroneComponent> ent, ref ComponentShutdown args)
    {
        _revision++;
        if (!TryComp<ExodroneConsoleComponent>(ent.Comp.Console, out var console) || TerminatingOrDeleted(ent.Comp.Console))
            return;

        console.Drone = null;
        console.SignalLost = true;
        _audio.PlayPvs(console.LossSound, ent.Comp.Console.Value);
        UpdateConsoleAlert((ent.Comp.Console.Value, console));
    }

    private void OnDroneExamined(Entity<ExodroneComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(ExodroneComponent)))
        {
            args.PushMarkup(Loc.GetString("exodrone-examine-slots", ("free", GetFreeSlots(ent)), ("total", ent.Comp.Slots)));
            if (ent.Comp.Tools.Count > 0)
                args.PushMarkup(Loc.GetString("exodrone-examine-tools", ("tools", string.Join(", ", ent.Comp.Tools.Select(GetToolName)))));
        }
    }

    private void OnFuelExamined(Entity<ExodroneFuelComponent> ent, ref ExaminedEvent args)
    {
        args.PushMarkup(Loc.GetString("exodrone-examine-fuel", ("uses", ent.Comp.Uses)));
    }

    #region Cargo

    private void OnDroneInteractUsing(Entity<ExodroneComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !TryComp<ItemComponent>(args.Used, out var item))
            return;

        args.Handled = true;
        // The drone covers the launcher, so a pellet used on the drone is most likely meant for the launcher.
        if (HasComp<ExodroneFuelComponent>(args.Used)
            && GetLauncher(ent) is { } launcher
            && _slots.TryInsert(launcher.Owner, launcher.Comp.FuelSlot, args.Used, args.User))
            return;

        string? problem = null;
        if (_whitelist.IsWhitelistPass(ent.Comp.ForbiddenCargo, args.Used))
            problem = "exodrone-popup-forbidden";
        else if (_item.GetSizePrototype(item.Size) > _item.GetSizePrototype(ent.Comp.MaxItemSize))
            problem = "exodrone-popup-too-big";
        else if (GetFreeSlots(ent) <= 0)
            problem = "exodrone-popup-full";

        if (problem != null)
        {
            _popup.PopupEntity(Loc.GetString(problem, ("item", args.Used)), ent, args.User);
            return;
        }

        if (_container.Insert(args.Used, GetCargo(ent)))
            _popup.PopupEntity(Loc.GetString("exodrone-popup-loaded", ("item", args.Used), ("drone", ent.Owner)), ent, args.User);
    }

    private void OnDroneGetVerbs(Entity<ExodroneComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null || GetCargo(ent).Count == 0)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("exodrone-verb-unload"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/eject.svg.192dpi.png")),
            Act = () =>
            {
                _container.EmptyContainer(GetCargo(ent), destination: Transform(user).Coordinates);
                _popup.PopupEntity(Loc.GetString("exodrone-popup-unloaded", ("drone", ent.Owner)), user, user);
            },
        });
    }

    private BaseContainer GetCargo(EntityUid drone)
    {
        return _container.EnsureContainer<Container>(drone, ExodroneComponent.CargoContainer);
    }

    private int GetFreeSlots(Entity<ExodroneComponent> ent)
    {
        return ent.Comp.Slots - ent.Comp.Tools.Count - GetCargo(ent).Count;
    }

    private void TakeLoot(Entity<ExodroneComponent> ent, EntProtoId loot)
    {
        if (GetFreeSlots(ent) <= 0)
        {
            AddLog(ent, Loc.GetString("exodrone-log-abandoned", ("item", ProtoMan.Index(loot).Name)));
            return;
        }

        var item = SpawnInContainerOrDrop(loot, ent, ExodroneComponent.CargoContainer);
        AddLog(ent, Loc.GetString("exodrone-log-acquired", ("item", Name(item))));
    }

    private void Jettison(Entity<ExodroneComponent> ent, EntityUid item, EntityUid user)
    {
        if (!GetCargo(ent).Contains(item))
            return;

        AddLog(ent, Loc.GetString("exodrone-log-jettisoned", ("item", Name(item))));
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):player} jettisoned {ToPrettyString(item)} from {ToPrettyString(ent)}");
        if (ent.Comp.Status == ExodroneStatus.Idle)
            _transform.DropNextTo(item, ent.Owner);
        else
            Del(item);
    }

    private bool HasForbiddenCargo(EntityUid uid, EntityWhitelist forbidden)
    {
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return false;

        foreach (var container in _container.GetAllContainers(uid, manager))
        {
            foreach (var contained in container.ContainedEntities)
            {
                if (_whitelist.IsWhitelistPass(forbidden, contained) || HasForbiddenCargo(contained, forbidden))
                    return true;
            }
        }

        return false;
    }

    private void SetTool(Entity<ExodroneComponent> ent, ProtoId<ExodroneToolPrototype> tool, bool installed)
    {
        if (ent.Comp.Status != ExodroneStatus.Idle || !ProtoMan.HasIndex(tool))
            return;

        if (!installed)
            ent.Comp.Tools.Remove(tool);
        else if (GetFreeSlots(ent) > 0 && !ent.Comp.Tools.Contains(tool))
            ent.Comp.Tools.Add(tool);

        _revision++;
    }

    private string GetToolName(ProtoId<ExodroneToolPrototype> tool)
    {
        return Loc.GetString(ProtoMan.Index(tool).Name);
    }

    #endregion

    #region Status

    private void SetStatus(Entity<ExodroneComponent> ent, ExodroneStatus status)
    {
        ent.Comp.Status = status;
        _revision++;
        if (!TryComp<ExodroneConsoleComponent>(ent.Comp.Console, out var console))
            return;

        _audio.PlayPvs(console.StatusSound, ent.Comp.Console.Value);
        UpdateConsoleAlert((ent.Comp.Console.Value, console));
    }

    private void StartWork(Entity<ExodroneComponent> ent, ExodroneStatus status, TimeSpan duration, string text)
    {
        ent.Comp.BusyText = text;
        ent.Comp.BusyStart = _timing.CurTime;
        ent.Comp.BusyEnd = ent.Comp.BusyStart + duration;
        SetStatus(ent, status);
    }

    private void FinishWork(Entity<ExodroneComponent> ent)
    {
        if (ent.Comp.Status == ExodroneStatus.Travel)
            Arrive(ent);
        else if (ent.Comp.Adventure != null)
            FinishAdventureDelay(ent);
        else
            FinishResource(ent);
    }

    private void AddLog(Entity<ExodroneComponent> ent, string message)
    {
        ent.Comp.Log.Insert(0, message);
        if (ent.Comp.Log.Count > ent.Comp.LogSize)
            ent.Comp.Log.RemoveAt(ent.Comp.Log.Count - 1);

        _revision++;
    }

    private string GetStatusText(ExodroneComponent drone)
    {
        return drone.Status switch
        {
            ExodroneStatus.Idle => Loc.GetString("exodrone-status-idle"),
            ExodroneStatus.Travel when drone.Target == null => Loc.GetString("exodrone-status-returning"),
            ExodroneStatus.Travel => Loc.GetString("exodrone-status-travel", ("site", GetSiteName(drone.Target))),
            _ => Loc.GetString("exodrone-status-exploring", ("site", drone.Site == null ? string.Empty : GetSiteName(drone.Site))),
        };
    }

    private FixedPoint2 GetMaxIntegrity(EntityUid drone)
    {
        return _destructible.DestroyedAt(drone);
    }

    /// <summary>
    /// Damages a drone that is away. One that cannot take it is lost with everything it carries.
    /// </summary>
    private void DamageDrone(Entity<ExodroneComponent> ent, FixedPoint2 amount)
    {
        if (_damageable.GetTotalDamage(ent.Owner) + amount >= GetMaxIntegrity(ent))
        {
            LoseDrone(ent);
            return;
        }

        _damageable.ChangeDamage(ent.Owner, new DamageSpecifier(ProtoMan.Index(ent.Comp.DamageType), amount), true);
        AddLog(ent, Loc.GetString("exodrone-log-damaged", ("damage", amount.Int())));
    }

    private void LoseDrone(Entity<ExodroneComponent> ent)
    {
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent)} was lost at {ent.Comp.Site?.Prototype.ID}");
        // Nothing may use the drone between now and the end of the tick.
        Del(ent.Owner);
    }

    private void SelfDestruct(Entity<ExodroneComponent> ent, EntityUid user)
    {
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):player} made {ToPrettyString(ent)} self-destruct");
        if (ent.Comp.Status == ExodroneStatus.Idle)
            _explosion.TriggerExplosive(ent, user: user);
        else
            LoseDrone(ent);
    }

    #endregion

    #region Travel

    private void UpdateLauncher(Entity<ExodroneLauncherComponent> ent)
    {
        var fuel = GetFuel(ent);
        _appearance.SetData(ent, ExodroneLauncherVisuals.Fuel, fuel?.Comp.Kind ?? ExodroneFuelType.None);
    }

    private Entity<ExodroneFuelComponent>? GetFuel(Entity<ExodroneLauncherComponent> launcher)
    {
        return _slots.GetItemOrNull(launcher.Owner, launcher.Comp.FuelSlot) is { } item && TryComp<ExodroneFuelComponent>(item, out var fuel)
            ? (item, fuel)
            : null;
    }

    /// <summary>
    /// The launcher that the drone lies on, if any.
    /// </summary>
    private Entity<ExodroneLauncherComponent>? GetLauncher(EntityUid drone)
    {
        var xform = Transform(drone);
        if (_container.IsEntityInContainer(drone) || !TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return null;

        foreach (var anchored in _map.GetAnchoredEntities(xform.GridUid.Value, grid, xform.Coordinates))
        {
            if (TryComp<ExodroneLauncherComponent>(anchored, out var launcher))
                return (anchored, launcher);
        }

        return null;
    }

    private string? GetTravelError(Entity<ExodroneComponent> ent)
    {
        if (ent.Comp.Status == ExodroneStatus.Exploration && ent.Comp.Encounter == null)
            return null;

        if (ent.Comp.Status != ExodroneStatus.Idle)
            return Loc.GetString("exodrone-error-busy");

        if (GetLauncher(ent) is not { } launcher)
            return Loc.GetString("exodrone-error-no-launcher");

        if (!_power.IsPowered(launcher.Owner))
            return Loc.GetString("exodrone-error-no-power");

        if (GetFuel(launcher) == null)
            return Loc.GetString("exodrone-error-no-fuel");

        if (ent.Comp.ForbiddenCargo is { } forbidden && HasForbiddenCargo(ent, forbidden))
            return Loc.GetString("exodrone-error-forbidden");

        return null;
    }

    /// <summary>
    /// How long one unit of distance would take if the drone left now.
    /// </summary>
    private TimeSpan GetTravelTime(Entity<ExodroneComponent> ent)
    {
        return ent.Comp.Status == ExodroneStatus.Idle && GetLauncher(ent) is { } launcher && GetFuel(launcher) is { } fuel
            ? fuel.Comp.TravelTime
            : ent.Comp.TravelTime;
    }

    private void Travel(Entity<ExodroneComponent> ent, int? siteId, EntityUid user)
    {
        if (GetTravelError(ent) != null)
            return;

        var sector = EnsureSector();
        var target = sector.Comp.Sites.FirstOrDefault(site => site.Id == siteId);
        // Null means the station here, both for where the drone is and where it goes.
        if (siteId != null && target == null || target == ent.Comp.Site)
            return;

        string start;
        if (ent.Comp.Site == null)
        {
            if (GetLauncher(ent) is not { } launcher || GetFuel(launcher) is not { } fuel)
                return;

            start = Name(launcher);
            ent.Comp.Launcher = launcher;
            ent.Comp.TravelTime = fuel.Comp.TravelTime;
            if (--fuel.Comp.Uses <= 0)
                QueueDel(fuel);

            _audio.PlayPvs(launcher.Comp.LaunchSound, launcher);
            Spawn(launcher.Comp.LaunchEffect, Transform(launcher).Coordinates);
            if (TryComp<PullableComponent>(ent, out var pullable))
                _pulling.TryStopPull(ent, pullable);

            _transform.SetCoordinates(ent, new EntityCoordinates(EnsureMap(sector), default));
        }
        else
        {
            start = GetSiteName(ent.Comp.Site);
        }

        var goal = target == null ? Loc.GetString("exodrone-station") : GetSiteName(target);
        AddLog(ent, Loc.GetString("exodrone-log-launched", ("start", start), ("goal", goal)));
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):player} sent {ToPrettyString(ent)} to {target?.Prototype.ID ?? "the station"}");

        ent.Comp.Target = target;
        StartWork(ent, ExodroneStatus.Travel, ent.Comp.TravelTime * ExodroneTravel.GetDistance(ent.Comp.Site?.Distance, target?.Distance), GetTravelText(target));
    }

    private string GetTravelText(ExodroneSite? target)
    {
        return target == null
            ? Loc.GetString("exodrone-status-returning")
            : Loc.GetString("exodrone-status-travel", ("site", GetSiteName(target)));
    }

    private EntityUid EnsureMap(Entity<ExodroneSectorComponent> sector)
    {
        if (Exists(sector.Comp.Map))
            return sector.Comp.Map.Value;

        var map = _map.CreateMap();
        _meta.SetEntityName(map, Name(sector));
        _map.SetPaused(map, true);
        sector.Comp.Map = map;
        return map;
    }

    private void Arrive(Entity<ExodroneComponent> ent)
    {
        ent.Comp.Site = ent.Comp.Target;
        if (ent.Comp.Site is not { } site)
        {
            Land(ent);
            return;
        }

        AddLog(ent, Loc.GetString(site.Revealed ? "exodrone-log-arrived" : "exodrone-log-discovered", ("site", site.Name), ("coordinates", site.Coordinates)));
        site.Revealed = true;
        SetStatus(ent, ExodroneStatus.Exploration);
    }

    private void Land(Entity<ExodroneComponent> ent)
    {
        var sector = EnsureSector();
        if (FindLandingLauncher(ent.Comp.Launcher) is { } launcher)
        {
            _transform.SetCoordinates(ent, Transform(launcher).Coordinates);
            AddLog(ent, Loc.GetString("exodrone-log-landed", ("launcher", Name(launcher))));
        }
        else if (_station.TryFindRandomTile(out _, out _, out _, out var coordinates))
        {
            _transform.SetCoordinates(ent, coordinates);
            _popup.PopupCoordinates(Loc.GetString("exodrone-popup-crash", ("drone", ent.Owner)), coordinates);
            var place = FormattedMessage.RemoveMarkupPermissive(_navMap.GetNearestBeaconString(ent.Owner));
            AddLog(ent, Loc.GetString("exodrone-log-crashed", ("place", place)));
        }
        else
        {
            StartWork(ent, ExodroneStatus.Travel, sector.Comp.LandingRetry, Loc.GetString("exodrone-status-waiting"));
            return;
        }

        _audio.PlayPvs(sector.Comp.LandingSound, ent);
        Spawn(sector.Comp.LandingEffect, Transform(ent).Coordinates);
        SetStatus(ent, ExodroneStatus.Idle);
    }

    private EntityUid? FindLandingLauncher(EntityUid? preferred)
    {
        if (HasComp<ExodroneLauncherComponent>(preferred) && !TerminatingOrDeleted(preferred) && !Paused(preferred.Value) && Transform(preferred.Value).Anchored)
            return preferred;

        var query = EntityQueryEnumerator<ExodroneLauncherComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.Anchored)
                return uid;
        }

        return null;
    }

    #endregion
}

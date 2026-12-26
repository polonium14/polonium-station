using Content.Server.Administration.Logs;
using Content.Server.Defusable.Systems;
using Content.Server.Electrocution;
using Content.Server.Popups;
using Content.Shared._Polonium.Objectives.Traitor;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Localizations;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Pinpointer;
using Content.Shared.Station.Components;
using Content.Shared.Station.Systems;
using Content.Shared.Trigger;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// Handles devices planted by traitors: scanners, bugs, door viruses, hoard markers and bombs.
/// </summary>
public sealed partial class ObjectiveDeviceSystem : EntitySystem
{
    [Dependency] private ElectrocutionSystem _electrocution = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private ObjectiveItemSystem _objectiveItem = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlantDeviceConditionComponent, ObjectiveAssignedEvent>(OnAssigned);
        SubscribeLocalEvent<PlantDeviceConditionComponent, ObjectiveAfterAssignEvent>(OnAfterAssign);
        SubscribeLocalEvent<PlantDeviceConditionComponent, ObjectiveGetProgressEvent>(OnGetProgress);

        SubscribeLocalEvent<ObjectiveDeviceComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<ObjectiveDeviceComponent, ObjectiveDevicePlantDoAfterEvent>(OnPlanted);
        SubscribeLocalEvent<ObjectiveDeviceComponent, InteractHandEvent>(OnInteractHand, before: [typeof(SharedItemSystem)]);
        SubscribeLocalEvent<ObjectiveDeviceComponent, ObjectiveDeviceRemoveDoAfterEvent>(OnRemoved);
        SubscribeLocalEvent<ObjectiveDeviceComponent, AnchorStateChangedEvent>(OnAnchorChanged);
        SubscribeLocalEvent<ObjectiveDeviceComponent, ExaminedEvent>(OnExamined);

        SubscribeLocalEvent<ObjectiveBombComponent, TriggerEvent>(OnBombTrigger);
        SubscribeLocalEvent<ObjectiveBombComponent, BombDetonatedEvent>(OnBombDetonated);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<WorkingObjectiveDeviceComponent, ObjectiveDeviceComponent>();
        while (query.MoveNext(out var uid, out var working, out var device))
        {
            if (now >= working.EndTime)
            {
                RemCompDeferred(uid, working);
                FinishWork((uid, device));
                continue;
            }

            if (device.PingInterval is not { } interval || now < working.NextPing)
                continue;

            working.NextPing = now + interval;
            _audio.PlayPvs(device.PingSound, uid);
        }
    }

    #region Objective

    private void OnAssigned(Entity<PlantDeviceConditionComponent> ent, ref ObjectiveAssignedEvent args)
    {
        if (args.Cancelled)
            return;

        if (GetStationGrid(args.Mind) is not { } grid)
        {
            args.Cancelled = true;
            return;
        }

        var groups = new List<BeaconGroup>(ent.Comp.Groups);
        _random.Shuffle(groups);
        foreach (var group in groups)
        {
            var places = GetPlaces(grid, group);
            if (places.Count == 0)
                continue;

            _random.Shuffle(places);
            var count = Math.Min(places.Count, _random.Next(ent.Comp.MinPlaces, ent.Comp.MaxPlaces + 1));
            ent.Comp.Group = group;
            ent.Comp.Places = places.GetRange(0, count);
            return;
        }

        args.Cancelled = true;
    }

    /// <summary>
    /// The main grid of the station the player is on, or of any station if they are away.
    /// </summary>
    public EntityUid? GetStationGrid(MindComponent mind)
    {
        if (mind.OwnedEntity is { } body && _station.GetOwningStation(body) is { } station)
            return _station.GetLargestGrid(station);

        foreach (var other in _station.GetStations())
        {
            if (_station.GetLargestGrid(other.AsNullable()) is { } grid)
                return grid;
        }

        return null;
    }

    private List<ObjectivePlace> GetPlaces(EntityUid grid, BeaconGroup group)
    {
        var places = new List<ObjectivePlace>();
        var query = EntityQueryEnumerator<NavMapBeaconComponent, TransformComponent, MetaDataComponent>();
        while (query.MoveNext(out _, out var beacon, out var xform, out var meta))
        {
            if (xform.GridUid == grid
                && beacon.Enabled
                && beacon.Text is { } name
                && meta.EntityPrototype is { } proto
                && group.Beacons.Contains(proto.ID))
                places.Add(new ObjectivePlace(name, xform.Coordinates));
        }

        return places;
    }

    private void OnAfterAssign(Entity<PlantDeviceConditionComponent> ent, ref ObjectiveAfterAssignEvent args)
    {
        if (ent.Comp.Group is not { } group)
            return;

        (string, object)[] locArgs =
        [
            ("places", GetPlaceNames(ent.Comp)),
            ("department", Loc.GetString(group.Name)),
            ("count", ent.Comp.Places.Count),
        ];
        _metaData.SetEntityName(ent, Loc.GetString(ent.Comp.Title, locArgs), args.Meta);
        _metaData.SetEntityDescription(ent, Loc.GetString(ent.Comp.Description, locArgs), args.Meta);
    }

    /// <summary>
    /// Names of the places that still need a visit.
    /// </summary>
    private static string GetPlaceNames(PlantDeviceConditionComponent comp)
    {
        var names = new List<string>();
        foreach (var place in comp.Places)
        {
            if (!place.Done && !names.Contains(place.Name))
                names.Add(place.Name);
        }

        return ContentLocalizationManager.FormatList(names);
    }

    private void OnGetProgress(Entity<PlantDeviceConditionComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (ent.Comp.Completed)
        {
            args.Progress = 1f;
            return;
        }

        if (ent.Comp.KeepPlanted)
        {
            args.Progress = ent.Comp.Planted is { } planted && !TerminatingOrDeleted(planted) ? 1f : 0f;
            return;
        }

        var done = 0;
        foreach (var place in ent.Comp.Places)
        {
            if (place.Done)
                done++;
        }

        args.Progress = done / (float) Math.Max(1, ent.Comp.Places.Count);
    }

    /// <summary>
    /// Finds an unfinished target place the entity is at.
    /// </summary>
    private ObjectivePlace? GetPlaceAt(EntityUid uid, PlantDeviceConditionComponent comp)
    {
        var coords = Transform(uid).Coordinates;
        foreach (var place in comp.Places)
        {
            if (!place.Done && place.Coordinates.IsValid(EntityManager) && _transform.InRange(coords, place.Coordinates, comp.Range))
                return place;
        }

        return null;
    }

    #endregion

    #region Planting

    private bool CanPlant(Entity<ObjectiveDeviceComponent> ent, EntityUid user)
    {
        return ent.Comp.AnyPlace
               || _objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(ent, out var objective)
               && GetPlaceAt(user, objective.Value.Comp) != null;
    }

    private void OnUseInHand(Entity<ObjectiveDeviceComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || ent.Comp.Planted)
            return;

        args.Handled = true;
        if (!CanPlant(ent, args.User))
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-device-wrong-place"), ent, args.User);
            return;
        }

        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.PlantDelay, new ObjectiveDevicePlantDoAfterEvent(), ent, target: ent, used: ent)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
        });
    }

    private void OnPlanted(Entity<ObjectiveDeviceComponent> ent, ref ObjectiveDevicePlantDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Planted)
            return;

        args.Handled = true;
        if (!CanPlant(ent, args.User) || !_hands.TryDrop(args.User, ent, Transform(args.User).Coordinates))
            return;

        if (!_transform.AnchorEntity(ent, Transform(ent)))
        {
            _popup.PopupEntity(Loc.GetString("traitor-objective-device-no-floor"), ent, args.User);
            return;
        }

        ent.Comp.Planted = true;
        if (_objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(ent, out var objective))
            objective.Value.Comp.Planted = ent;

        if (ent.Comp.WorkTime is { } workTime)
        {
            var working = EnsureComp<WorkingObjectiveDeviceComponent>(ent);
            working.EndTime = _timing.CurTime + workTime;
            working.NextPing = _timing.CurTime + (ent.Comp.PingInterval ?? TimeSpan.Zero);
        }

        if (TryComp<StealAreaComponent>(ent, out var area) && _mind.TryGetMind(args.User, out var mindId, out _))
        {
            area.Owners.Add(mindId);
            area.OwnerCount = area.Owners.Count;
            Dirty(ent, area);
        }

        _popup.PopupEntity(Loc.GetString("traitor-objective-device-planted", ("device", ent.Owner)), ent, args.User);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} planted {ToPrettyString(ent):entity} at {Transform(ent).Coordinates:coordinates}");
    }

    private void OnInteractHand(Entity<ObjectiveDeviceComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || !ent.Comp.Planted)
            return;

        args.Handled = true;
        _popup.PopupEntity(Loc.GetString("traitor-objective-device-removing", ("device", ent.Owner)), ent, args.User);
        _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, args.User, ent.Comp.RemoveDelay, new ObjectiveDeviceRemoveDoAfterEvent(), ent, target: ent)
        {
            NeedHand = true,
            BreakOnMove = true,
            BreakOnDamage = true,
        });
    }

    private void OnRemoved(Entity<ObjectiveDeviceComponent> ent, ref ObjectiveDeviceRemoveDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || !ent.Comp.Planted)
            return;

        args.Handled = true;
        _transform.Unanchor(ent, Transform(ent));
        _hands.PickupOrDrop(args.User, ent);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(args.User):player} removed planted {ToPrettyString(ent):entity}");
    }

    private void OnAnchorChanged(Entity<ObjectiveDeviceComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (args.Anchored || !ent.Comp.Planted)
            return;

        ent.Comp.Planted = false;
        RemCompDeferred<WorkingObjectiveDeviceComponent>(ent);
        if (_objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(ent, out var objective) && objective.Value.Comp.Planted == ent.Owner)
            objective.Value.Comp.Planted = null;

        if (!TryComp<StealAreaComponent>(ent, out var area) || TerminatingOrDeleted(ent))
            return;

        area.Owners.Clear();
        area.OwnerCount = 0;
        Dirty(ent, area);
    }

    private void OnExamined(Entity<ObjectiveDeviceComponent> ent, ref ExaminedEvent args)
    {
        if (TryComp<WorkingObjectiveDeviceComponent>(ent, out var working))
        {
            var left = Math.Max(0, (int) (working.EndTime - _timing.CurTime).TotalSeconds);
            args.PushMarkup(Loc.GetString("traitor-objective-device-examine-working", ("seconds", left)));
        }

        // only the agent knows what it is for
        if (_objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(ent, out var objective)
            && _objectiveItem.OwnsObjective(args.Examiner, objective.Value))
            args.PushMarkup(Loc.GetString("traitor-objective-device-examine-places", ("places", GetPlaceNames(objective.Value.Comp))));
    }

    #endregion

    #region Effects

    private void FinishWork(Entity<ObjectiveDeviceComponent> ent)
    {
        if (!_objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(ent, out var objective)
            || GetPlaceAt(ent, objective.Value.Comp) is not { } place)
            return;

        var condition = objective.Value.Comp;
        if (HasComp<DoorVirusComponent>(ent))
        {
            if (condition.Group is { } group)
                MessWithDoors(ent, group);

            condition.Completed = true;
            BurnOut(ent);
            return;
        }

        if (!HasComp<MappingScannerComponent>(ent))
            return;

        place.Done = true;
        foreach (var other in condition.Places)
        {
            if (other.Done)
                continue;

            _popup.PopupEntity(Loc.GetString("traitor-objective-scanner-next"), ent);
            _transform.Unanchor(ent, Transform(ent));
            return;
        }

        condition.Completed = true;
        BurnOut(ent);
    }

    private void BurnOut(EntityUid uid)
    {
        _popup.PopupCoordinates(Loc.GetString("traitor-objective-device-burned-out", ("device", uid)), Transform(uid).Coordinates);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(uid):entity} finished working");
        QueueDel(uid);
    }

    private void MessWithDoors(EntityUid device, BeaconGroup group)
    {
        var grid = Transform(device).GridUid;
        var query = EntityQueryEnumerator<AirlockComponent, DoorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var door, out var xform))
        {
            // an airlock belongs to the department of the nearest station beacon
            if (xform.GridUid != grid
                || !_navMap.TryGetNearestBeacon((uid, xform), out var beacon, out _)
                || Prototype(beacon.Value) is not { } proto
                || !group.Beacons.Contains(proto.ID))
                continue;

            switch (_random.Next(3))
            {
                case 0:
                    _door.TryOpen(uid, door);
                    break;
                case 1:
                    if (TryComp<DoorBoltComponent>(uid, out var bolt))
                        _door.SetBoltsDown((uid, bolt), true);
                    break;
                default:
                    if (TryComp<ElectrifiedComponent>(uid, out var electrified))
                        _electrocution.SetElectrified((uid, electrified), true);
                    break;
            }
        }
    }

    private void OnBombTrigger(Entity<ObjectiveBombComponent> ent, ref TriggerEvent args)
    {
        if (args.Key == ent.Comp.Key)
            CompleteBombObjective(ent);
    }

    /// <summary>
    /// A wrong wire blows the bomb up without triggering it.
    /// </summary>
    private void OnBombDetonated(Entity<ObjectiveBombComponent> ent, ref BombDetonatedEvent args)
    {
        CompleteBombObjective(ent);
    }

    private void CompleteBombObjective(EntityUid bomb)
    {
        if (_objectiveItem.TryGetObjective<PlantDeviceConditionComponent>(bomb, out var objective)
            && GetPlaceAt(bomb, objective.Value.Comp) != null)
            objective.Value.Comp.Completed = true;
    }

    #endregion
}

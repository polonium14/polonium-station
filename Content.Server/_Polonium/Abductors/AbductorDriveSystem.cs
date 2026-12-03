using System.Numerics;
using Content.Server.Chat.Systems;
using Content.Server.Shuttles.Systems;
using Content.Shared._Polonium.Abductors;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.Popups;
using Content.Shared.Shuttles.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

/// <summary>
/// Runs the drive of an abductor ship: keeps its charge, hides the ship from radars and jumps it around the station.
/// </summary>
public sealed partial class AbductorDriveSystem : EntitySystem
{
    [Dependency] private AbductorGlandSystem _glands = default!;
    [Dependency] private AbductorHypothesisSystem _hypotheses = default!;
    [Dependency] private AbductorShipSystem _ship = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleConsoleSystem _shuttleConsole = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly HashSet<EntityUid> _carriers = new();
    private List<Entity<MapGridComponent>> _grids = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AbductorDriveComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<AbductorDriveComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<AbductorExperimentRecordedEvent>(OnExperiment);
        SubscribeLocalEvent<AbductorHypothesisConfirmedEvent>(OnHypothesisConfirmed);

        Subs.BuiEvents<AbductorDriveComponent>(AbductorDriveUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnOpened);
            subs.Event<AbductorDriveToggleCloakMessage>(OnToggleCloak);
            subs.Event<AbductorDriveJumpMessage>(OnJump);
            subs.Event<AbductorDriveBurnCreditMessage>(OnBurnCredit);
            subs.Event<AbductorDriveResonanceMessage>(OnResonance);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<AbductorDriveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var drive, out var xform))
        {
            if (now < drive.NextUpdate)
                continue;

            drive.NextUpdate = now + drive.UpdateInterval;
            if (xform.GridUid is { } grid)
                Tick((uid, drive), grid);
        }
    }

    /// <summary>
    /// Turns the cloak on or off. It does not come on without charge.
    /// </summary>
    public bool TrySetCloak(Entity<AbductorDriveComponent> ent, bool cloaked, EntityUid? user = null)
    {
        if (ent.Comp.Cloaked == cloaked || Transform(ent).GridUid is not { } grid)
            return false;

        if (cloaked && ent.Comp.ResonanceEnd != null)
        {
            Deny(ent, user, "abductor-drive-resonating");
            return false;
        }

        if (cloaked && ent.Comp.Charge <= 0f)
        {
            Deny(ent, user, "abductor-drive-no-charge");
            return false;
        }

        SetCloaked(ent, grid, cloaked);
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):user} turned the cloak of the abductor ship {ToPrettyString(grid):ship} {(cloaked ? "on" : "off")}");
        UpdateUi(ent);
        return true;
    }

    /// <summary>
    /// Sends the ship through hyperspace to a random free spot around the station.
    /// </summary>
    public bool TryJump(Entity<AbductorDriveComponent> ent, EntityUid? user = null)
    {
        var drive = ent.Comp;
        if (Transform(ent).GridUid is not { } grid
            || !TryComp<AbductorShipComponent>(grid, out var ship)
            || ship.StationGrid is not { } station
            || TerminatingOrDeleted(station))
        {
            Deny(ent, user, "abductor-drive-no-destination");
            return false;
        }

        if (_ship.IsInFlight(grid))
        {
            Deny(ent, user, "abductor-drive-in-flight");
            return false;
        }

        if (drive.ResonanceEnd != null)
        {
            Deny(ent, user, "abductor-drive-resonating");
            return false;
        }

        var now = _timing.CurTime;
        if (now < drive.NextJump)
        {
            Deny(ent, user, "abductor-drive-cooling");
            return false;
        }

        if (drive.Charge < drive.JumpCost)
        {
            Deny(ent, user, "abductor-drive-no-charge");
            return false;
        }

        if (!_shuttle.CanFTL(grid, out var reason))
        {
            if (user != null)
                _popup.PopupEntity(reason, ent, user.Value);

            return false;
        }

        if (!TryPickDestination(ent, grid, station, out var destination, out var angle))
        {
            Deny(ent, user, "abductor-drive-no-destination");
            return false;
        }

        drive.Charge -= drive.JumpCost;
        drive.NextJump = now + drive.JumpCooldown;
        if (drive.AnnounceAt != null)
            drive.AnnounceAt = now + drive.AnnounceDelay;

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user):user} jumped the abductor ship {ToPrettyString(grid):ship} to {destination}");
        _shuttle.FTLToCoordinates(grid, EnsureComp<ShuttleComponent>(grid), destination, angle, drive.JumpStartupTime, drive.JumpTravelTime);
        UpdateUi(ent);
        return true;
    }

    /// <summary>
    /// Charge per minute the cloak takes where the ship is now: the farther from the station, the more.
    /// </summary>
    public float GetCloakDrain(Entity<AbductorDriveComponent> ent)
    {
        var drive = ent.Comp;
        if (Transform(ent).GridUid is not { } grid
            || !TryComp<AbductorShipComponent>(grid, out var ship)
            || ship.StationGrid is not { } station
            || !TryGetGeometry(grid, station, out var geometry)
            || geometry.Map != Transform(grid).MapUid)
        {
            return drive.MinCloakDrain;
        }

        var (shipPosition, shipRotation) = _transform.GetWorldPositionRotation(grid);
        var shipCentre = shipPosition + shipRotation.RotateVec(geometry.ShipBox.Center);
        var distance = (shipCentre - geometry.StationBox.Center).Length() - geometry.StationRadius - geometry.ShipRadius;
        var span = Math.Max(drive.MaxJumpDistance - drive.MinJumpDistance, float.Epsilon);
        var share = Math.Clamp((distance - drive.MinJumpDistance) / span, 0f, 1f);
        return MathHelper.Lerp(drive.MinCloakDrain, drive.MaxCloakDrain, share);
    }

    /// <summary>
    /// Turns one credit of the ship into charge.
    /// </summary>
    public bool TryBurnCredit(Entity<AbductorDriveComponent> ent, EntityUid? user = null)
    {
        if (Transform(ent).GridUid is not { } grid)
            return false;

        if (ent.Comp.Charge >= ent.Comp.MaxCharge)
        {
            Deny(ent, user, "abductor-drive-full");
            return false;
        }

        if (!_ship.TrySpend(grid, 1))
        {
            Deny(ent, user, "abductor-drive-no-credits");
            return false;
        }

        AddCharge(ent, ent.Comp.ChargePerCredit);
        return true;
    }

    /// <summary>
    /// Starts the resonance the Curator has asked for: until it ends, every woken gland on the station acts in waves.
    /// The cloak goes down for that time and the station is told at once.
    /// </summary>
    public bool TryStartResonance(Entity<AbductorDriveComponent> ent, EntityUid? user = null)
    {
        var drive = ent.Comp;
        if (Transform(ent).GridUid is not { } grid)
            return false;

        if (drive.ResonanceEnd != null)
        {
            Deny(ent, user, "abductor-drive-resonating");
            return false;
        }

        if (!_hypotheses.IsResonanceOpen(grid))
        {
            Deny(ent, user, "abductor-drive-resonance-locked");
            return false;
        }

        if (_ship.IsInFlight(grid))
        {
            Deny(ent, user, "abductor-drive-in-flight");
            return false;
        }

        if (drive.Charge < drive.ResonanceCost)
        {
            Deny(ent, user, "abductor-drive-no-charge");
            return false;
        }

        if (CountCarriers() == 0)
        {
            Deny(ent, user, "abductor-drive-resonance-no-carriers");
            return false;
        }

        var now = _timing.CurTime;
        drive.Charge = 0f;
        drive.ResonanceEnd = now + drive.ResonanceDuration;
        drive.NextWave = now + drive.ResonanceInterval;
        if (drive.Cloaked)
            SetCloaked(ent, grid, false);

        drive.AnnounceAt = null;
        Announce(grid, drive.ResonanceAnnouncement, drive.AnnouncementColor);
        Say(grid, drive.ResonanceStartedLine);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(user):user} started the gland resonance from the abductor ship {ToPrettyString(grid):ship}");
        UpdateUi(ent);
        return true;
    }

    private void OnMapInit(Entity<AbductorDriveComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
        if (Transform(ent).GridUid is { } grid)
            SetCloaked(ent, grid, ent.Comp.Cloaked);
    }

    private void OnShutdown(Entity<AbductorDriveComponent> ent, ref ComponentShutdown args)
    {
        if (Transform(ent).GridUid is not { } grid || TerminatingOrDeleted(grid))
            return;

        if (ent.Comp.Cloaked)
            _shuttle.RemoveIFFFlag(grid, IFFFlags.Hide);

        if (ent.Comp.ResonanceEnd == null)
            return;

        ent.Comp.ResonanceEnd = null;
        Announce(grid, ent.Comp.ResonanceEndAnnouncement, ent.Comp.AnnouncementColor);
        Say(grid, ent.Comp.ResonanceBrokenLine);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"The gland resonance of the abductor ship {ToPrettyString(grid):ship} broke with its drive console");
    }

    private void OnExperiment(ref AbductorExperimentRecordedEvent args)
    {
        var query = EntityQueryEnumerator<AbductorDriveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var drive, out var xform))
        {
            if (xform.GridUid == args.Ship)
                AddCharge((uid, drive), drive.ExperimentCharge);
        }
    }

    private void OnHypothesisConfirmed(ref AbductorHypothesisConfirmedEvent args)
    {
        var query = EntityQueryEnumerator<AbductorDriveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var drive, out var xform))
        {
            if (xform.GridUid == args.Ship)
                AddCharge((uid, drive), drive.HypothesisCharge);
        }
    }

    private void OnOpened(Entity<AbductorDriveComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent, true);
    }

    private void OnToggleCloak(Entity<AbductorDriveComponent> ent, ref AbductorDriveToggleCloakMessage args)
    {
        if (HasComp<AbductorComponent>(args.Actor))
            TrySetCloak(ent, !ent.Comp.Cloaked, args.Actor);
    }

    private void OnJump(Entity<AbductorDriveComponent> ent, ref AbductorDriveJumpMessage args)
    {
        if (HasComp<AbductorComponent>(args.Actor))
            TryJump(ent, args.Actor);
    }

    private void OnBurnCredit(Entity<AbductorDriveComponent> ent, ref AbductorDriveBurnCreditMessage args)
    {
        if (HasComp<AbductorComponent>(args.Actor))
            TryBurnCredit(ent, args.Actor);
    }

    private void OnResonance(Entity<AbductorDriveComponent> ent, ref AbductorDriveResonanceMessage args)
    {
        if (HasComp<AbductorComponent>(args.Actor))
            TryStartResonance(ent, args.Actor);
    }

    private void Tick(Entity<AbductorDriveComponent> ent, EntityUid grid)
    {
        var drive = ent.Comp;
        var minutes = (float) drive.UpdateInterval.TotalMinutes;
        var change = CountCarriers() * drive.CarrierIncome * minutes;
        if (drive.Cloaked)
            change -= GetCloakDrain(ent) * minutes;

        drive.Charge = Math.Clamp(drive.Charge + change, 0f, drive.MaxCharge);

        if (drive.Cloaked && drive.Charge <= 0f)
        {
            SetCloaked(ent, grid, false);
            Say(grid, drive.StarvedLine);
        }
        else if (drive.Cloaked && drive.Charge <= drive.LowCharge && !drive.WarnedLow)
        {
            drive.WarnedLow = true;
            Say(grid, drive.LowLine);
        }
        else if (drive.Charge >= drive.LowCharge * 2f)
        {
            drive.WarnedLow = false;
        }

        if (drive.AnnounceAt is { } at && _timing.CurTime >= at && !_ship.IsInFlight(grid))
        {
            drive.AnnounceAt = null;
            Announce(grid, drive.Announcement, drive.AnnouncementColor);
            _adminLog.Add(LogType.Action, LogImpact.Medium, $"The station was told about the uncloaked abductor ship {ToPrettyString(grid):ship}");
        }

        if (drive.ResonanceEnd is { } end)
            TickResonance(ent, grid, end);

        UpdateUi(ent);
    }

    private void TickResonance(Entity<AbductorDriveComponent> ent, EntityUid grid, TimeSpan end)
    {
        var drive = ent.Comp;
        var now = _timing.CurTime;
        if (now >= drive.NextWave)
        {
            drive.NextWave += drive.ResonanceInterval;
            if (CountCarriers() == 0)
            {
                EndResonance(ent, grid);
                Say(grid, drive.ResonanceFadedLine);
                _adminLog.Add(LogType.Action, LogImpact.Medium, $"The gland resonance of the abductor ship {ToPrettyString(grid):ship} faded with no gland carriers left");
                return;
            }

            foreach (var carrier in _carriers)
            {
                SpawnAtPosition(drive.ResonanceEffect, Transform(carrier).Coordinates);
            }

            _glands.Resonate();
        }

        if (now < end)
            return;

        EndResonance(ent, grid);
        _adminLog.Add(LogType.Action, LogImpact.High, $"The gland resonance of the abductor ship {ToPrettyString(grid):ship} ran to the end");

        var ev = new AbductorResonanceCompletedEvent(grid);
        RaiseLocalEvent(grid, ref ev, true);
    }

    private void EndResonance(Entity<AbductorDriveComponent> ent, EntityUid grid)
    {
        ent.Comp.ResonanceEnd = null;
        Announce(grid, ent.Comp.ResonanceEndAnnouncement, ent.Comp.AnnouncementColor);
    }

    private void Announce(EntityUid grid, LocId message, Color color)
    {
        _chat.DispatchFilteredAnnouncement(
            Filter.BroadcastMap(Transform(grid).MapID),
            Loc.GetString(message),
            colorOverride: color);
    }

    private void SetCloaked(Entity<AbductorDriveComponent> ent, EntityUid grid, bool cloaked)
    {
        ent.Comp.Cloaked = cloaked;
        if (cloaked)
        {
            _shuttle.AddIFFFlag(grid, IFFFlags.Hide);
            ent.Comp.AnnounceAt = null;
            return;
        }

        _shuttle.RemoveIFFFlag(grid, IFFFlags.Hide);
        ent.Comp.AnnounceAt = _timing.CurTime + ent.Comp.AnnounceDelay;
    }

    private void AddCharge(Entity<AbductorDriveComponent> ent, float charge)
    {
        ent.Comp.Charge = Math.Clamp(ent.Comp.Charge + charge, 0f, ent.Comp.MaxCharge);
        UpdateUi(ent);
    }

    private bool TryPickDestination(
        Entity<AbductorDriveComponent> ent,
        EntityUid ship,
        EntityUid station,
        out EntityCoordinates destination,
        out Angle angle)
    {
        destination = default;
        angle = default;

        if (!TryGetGeometry(ship, station, out var geometry))
            return false;

        angle = geometry.StationRotation;
        for (var attempt = 0; attempt < ent.Comp.JumpAttempts; attempt++)
        {
            var distance = geometry.StationRadius + geometry.ShipRadius + _random.NextFloat(ent.Comp.MinJumpDistance, ent.Comp.MaxJumpDistance);
            var center = geometry.StationBox.Center + _random.NextAngle().ToVec() * distance;
            var clearance = Box2.CenteredAround(center, new Vector2((geometry.ShipRadius + ent.Comp.JumpClearance) * 2f));

            _grids.Clear();
            _map.FindGridsIntersecting(geometry.Map, clearance, ref _grids, includeMap: false);
            if (_grids.Count > 0)
                continue;

            destination = new EntityCoordinates(geometry.Map, center - angle.RotateVec(geometry.ShipBox.Center));
            return true;
        }

        return false;
    }

    private bool TryGetGeometry(EntityUid ship, EntityUid station, out DriveGeometry geometry)
    {
        geometry = default;
        if (TerminatingOrDeleted(station))
            return false;

        var stationXform = Transform(station);
        if (stationXform.MapUid is not { } map
            || !TryComp<MapGridComponent>(station, out var stationGrid)
            || !TryComp<MapGridComponent>(ship, out var shipGrid))
        {
            return false;
        }

        var (_, stationRotation, stationMatrix) = _transform.GetWorldPositionRotationMatrix(stationXform);
        var stationBox = stationMatrix.TransformBox(stationGrid.LocalAABB);
        geometry = new DriveGeometry(
            map,
            stationBox,
            MathF.Max(stationBox.Width, stationBox.Height) / 2f,
            stationRotation,
            shipGrid.LocalAABB,
            shipGrid.LocalAABB.Size.Length() / 2f);
        return true;
    }

    /// <summary>
    /// Where the station is and how much room the station and the ship take, as circles around their centres.
    /// </summary>
    private readonly record struct DriveGeometry(
        EntityUid Map,
        Box2 StationBox,
        float StationRadius,
        Angle StationRotation,
        Box2 ShipBox,
        float ShipRadius);

    private int CountCarriers()
    {
        _carriers.Clear();
        _glands.GetCarriers(_carriers);
        return _carriers.Count;
    }

    private void Say(EntityUid grid, ProtoId<AbductorCuratorLinePrototype> line)
    {
        if (TryComp<AbductorShipComponent>(grid, out var ship))
            _ship.Say((grid, ship), line);
    }

    private void Deny(EntityUid console, EntityUid? user, LocId reason)
    {
        if (user != null)
            _popup.PopupEntity(Loc.GetString(reason), console, user.Value);
    }

    private void UpdateUi(Entity<AbductorDriveComponent> ent, bool withRadar = false)
    {
        if (!_ui.IsUiOpen(ent.Owner, AbductorDriveUiKey.Key))
            return;

        var drive = ent.Comp;
        var grid = Transform(ent).GridUid;
        var now = _timing.CurTime;
        var cooldown = Math.Max(0, (int) Math.Ceiling((drive.NextJump - now).TotalSeconds));
        var resonance = drive.ResonanceEnd is { } end ? Math.Max(1, (int) Math.Ceiling((end - now).TotalSeconds)) : 0;
        _ui.SetUiState(ent.Owner, AbductorDriveUiKey.Key, new AbductorDriveBuiState(
            drive.Charge,
            drive.MaxCharge,
            CountCarriers() * drive.CarrierIncome,
            GetCloakDrain(ent),
            drive.Cloaked,
            _ship.IsInFlight(grid),
            drive.JumpCost,
            cooldown,
            grid is { } ship ? _ship.GetBalance(ship) : 0,
            drive.ChargePerCredit,
            _hypotheses.IsResonanceOpen(grid),
            drive.ResonanceCost,
            resonance,
            withRadar ? _shuttleConsole.GetNavState(ent.Owner, _shuttleConsole.GetAllDocks()) : null));
    }
}

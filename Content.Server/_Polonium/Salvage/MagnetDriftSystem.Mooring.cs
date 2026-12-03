using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Server._Polonium.Explosion;
using Content.Server.Administration.Logs;
using Content.Server.Radio.EntitySystems;
using Content.Server.Salvage.Magnet;
using Content.Shared._Polonium.Salvage;
using Content.Shared.Construction.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Radio;
using Content.Shared.Trigger.Systems;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Salvage;

public sealed partial class MagnetDriftSystem
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TriggerSystem _trigger = default!;

    private static readonly ProtoId<RadioChannelPrototype> SupplyChannel = "Supply";
    private static readonly LocId PinnedPopup = "mooring-buoy-pinned";
    private static readonly LocId NotAnchored = "mooring-buoy-not-anchored";
    private static readonly LocId AlreadyMoored = "mooring-buoy-already-moored";
    private static readonly LocId StationLimit = "mooring-buoy-station-limit";
    private static readonly LocId FuseRunning = "mooring-buoy-fuse-running";
    private static readonly LocId EmptyChamber = "mooring-buoy-empty";
    private static readonly LocId DudPopup = "mooring-buoy-dud";
    private static readonly LocId OverloadPopup = "mooring-buoy-overloaded";
    private static readonly LocId ExaminePinned = "mooring-buoy-examine-pinned";
    private static readonly LocId ExamineLoaded = "mooring-buoy-examine-loaded";
    private static readonly LocId UnmooredAnnouncement = "mooring-buoy-unmoored-announcement";
    private static readonly LocId LowTimeAnnouncement = "mooring-buoy-low-time-announcement";
    private static readonly LocId BrokeOffAnnouncement = "magnet-object-broke-off-announcement";

    /// <summary>
    /// Pinned objects whose buoy was unanchored or removed. Checked a tick later,
    /// because a grid split unanchors and re-anchors the buoy in one go.
    /// </summary>
    private readonly HashSet<EntityUid> _mooringChecks = new();

    private readonly List<EntityUid> _expired = new();

    /// <summary>
    /// Buoys whose ram is still moving, so their visuals change once it stops.
    /// </summary>
    private readonly HashSet<EntityUid> _movingRams = new();

    private readonly List<EntityUid> _stoppedRams = new();

    /// <summary>
    /// Buoys whose fuse is running.
    /// </summary>
    private readonly HashSet<EntityUid> _fuses = new();

    private readonly List<EntityUid> _burntFuses = new();

    private void InitializeMooring()
    {
        SubscribeLocalEvent<ExplosionQueueingEvent>(OnExplosionQueueing);

        SubscribeLocalEvent<MooringBuoyComponent, ActivateInWorldEvent>(OnBuoyActivate);
        SubscribeLocalEvent<MooringBuoyComponent, AnchorStateChangedEvent>(OnBuoyAnchorChanged);
        SubscribeLocalEvent<MooringBuoyComponent, ComponentShutdown>(OnBuoyShutdown);
        SubscribeLocalEvent<MooringBuoyComponent, ExaminedEvent>(OnBuoyExamined);
    }

    private void OnBuoyActivate(Entity<MooringBuoyComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;
        TryDetonate(ent, args.User);
    }

    /// <summary>
    /// Starts the fuse of the charge in the buoy's chamber. When it runs out, the blast pins the object the buoy is anchored on.
    /// </summary>
    public bool TryDetonate(Entity<MooringBuoyComponent> buoy, EntityUid user)
    {
        if (buoy.Comp.DetonateAt != null)
            return false;

        var charge = _itemSlots.GetItemOrNull(buoy.Owner, buoy.Comp.ChargeSlot);

        var reason = GetPinBlocker(buoy, out _);
        if (reason == null && charge == null)
            reason = EmptyChamber;

        if (reason != null || charge is not { } loaded)
        {
            _popup.PopupEntity(Loc.GetString(reason ?? EmptyChamber), buoy, user);
            return false;
        }

        _adminLog.Add(LogType.Trigger, LogImpact.Medium,
            $"{ToPrettyString(user):user} started the fuse of {ToPrettyString(loaded):entity} in {ToPrettyString(buoy):entity}");

        buoy.Comp.DetonateAt = _timing.CurTime + buoy.Comp.FuseTime;
        buoy.Comp.FuseStartedBy = user;
        _fuses.Add(buoy);
        _itemSlots.SetLock(buoy.Owner, buoy.Comp.ChargeSlot, true);
        _audio.PlayPvs(buoy.Comp.ArmSound, buoy);
        return true;
    }

    private void UpdateFuses(TimeSpan now)
    {
        if (_fuses.Count == 0)
            return;

        _burntFuses.Clear();
        foreach (var uid in _fuses)
        {
            if (!TryComp<MooringBuoyComponent>(uid, out var buoy) ||
                buoy.DetonateAt is not { } detonateAt ||
                now >= detonateAt && !Paused(uid))
            {
                _burntFuses.Add(uid);
            }
        }

        foreach (var uid in _burntFuses)
        {
            _fuses.Remove(uid);
            if (TryComp<MooringBuoyComponent>(uid, out var buoy) && buoy.DetonateAt != null)
                Detonate((uid, buoy));
        }
    }

    private void Detonate(Entity<MooringBuoyComponent> buoy)
    {
        var user = buoy.Comp.FuseStartedBy;
        buoy.Comp.DetonateAt = null;
        buoy.Comp.FuseStartedBy = null;

        var charge = _itemSlots.GetItemOrNull(buoy.Owner, buoy.Comp.ChargeSlot);
        if (charge != null)
            _trigger.Trigger(charge.Value, user);

        if (TerminatingOrDeleted(buoy) || EntityManager.IsQueuedForDeletion(buoy) || buoy.Comp.Grid != null)
            return;

        _itemSlots.SetLock(buoy.Owner, buoy.Comp.ChargeSlot, false);

        if (charge == null || (!TerminatingOrDeleted(charge) && !EntityManager.IsQueuedForDeletion(charge.Value)))
            _popup.PopupEntity(Loc.GetString(DudPopup), buoy);
    }

    private void OnExplosionQueueing(ref ExplosionQueueingEvent args)
    {
        var cause = args.Cause;
        if (args.TotalIntensity <= 0f ||
            !TryGetChamberBuoy(cause, out var buoy) ||
            GetPinBlocker(buoy.Value, out var obj) != null)
        {
            return;
        }

        var absorbed = MathF.Min(args.TotalIntensity, buoy.Value.Comp.Capacity);
        args.TotalIntensity -= absorbed;

        SpawnAtPosition(buoy.Value.Comp.ExhaustEffect, Transform(buoy.Value).Coordinates);
        _audio.PlayPvs(buoy.Value.Comp.BlastSound, buoy.Value);

        if (args.TotalIntensity > 0f)
        {
            _popup.PopupEntity(Loc.GetString(OverloadPopup), buoy.Value, PopupType.LargeCaution);
            _adminLog.Add(LogType.Explosion, LogImpact.High,
                $"{ToPrettyString(buoy.Value):entity} was torn apart by {ToPrettyString(cause):entity}, {args.TotalIntensity} intensity went off");
            _damageable.TryChangeDamage(buoy.Value.Owner, buoy.Value.Comp.OverloadDamage, ignoreResistances: true);
            return;
        }

        _adminLog.Add(LogType.Explosion, LogImpact.Medium,
            $"{ToPrettyString(buoy.Value):entity} took the whole blast of {ToPrettyString(cause):entity} with intensity {absorbed}");
        Pin(buoy.Value, obj!.Value, TimeSpan.FromSeconds(absorbed * buoy.Value.Comp.SecondsPerIntensity));
    }

    private bool TryGetChamberBuoy(EntityUid uid, [NotNullWhen(true)] out Entity<MooringBuoyComponent>? buoy)
    {
        var current = uid;

        while (_container.TryGetContainingContainer((current, null, null), out var container))
        {
            if (TryComp<MooringBuoyComponent>(container.Owner, out var comp) && container.ID == comp.ChargeSlot)
            {
                buoy = (container.Owner, comp);
                return true;
            }

            current = container.Owner;
        }

        buoy = null;
        return false;
    }

    private LocId? GetPinBlocker(Entity<MooringBuoyComponent> buoy, out Entity<MagnetObjectComponent>? obj)
    {
        obj = null;
        var xform = Transform(buoy);

        if (!xform.Anchored || xform.GridUid is not { } grid || !_objectQuery.TryComp(grid, out var comp))
            return NotAnchored;

        obj = (grid, comp);

        if (comp.State == MagnetObjectState.Moored)
            return AlreadyMoored;

        if (TryComp<SalvageMagnetDriftComponent>(comp.Station, out var drift) && drift.MooredObject != null)
            return StationLimit;

        if (IsOtherFuseRunning(buoy, comp.Station))
            return FuseRunning;

        return null;
    }

    /// <summary>
    /// Whether another buoy anchored on an object of the same station is counting down, which reserves the station's one pinned object.
    /// </summary>
    private bool IsOtherFuseRunning(EntityUid buoy, EntityUid station)
    {
        foreach (var other in _fuses)
        {
            if (other != buoy &&
                Transform(other) is { Anchored: true, GridUid: { } grid } &&
                _objectQuery.TryComp(grid, out var obj) &&
                obj.Station == station)
            {
                return true;
            }
        }

        return false;
    }

    private void OnBuoyAnchorChanged(Entity<MooringBuoyComponent> ent, ref AnchorStateChangedEvent args)
    {
        if (!args.Anchored && ent.Comp.Grid is { } grid)
            _mooringChecks.Add(grid);
    }

    private void OnBuoyShutdown(Entity<MooringBuoyComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Grid is { } grid)
            _mooringChecks.Add(grid);
    }

    private void OnBuoyExamined(Entity<MooringBuoyComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Grid != null)
        {
            var minutes = Math.Max(1, (int) Math.Ceiling((ent.Comp.PinnedUntil - _timing.CurTime).TotalMinutes));
            args.PushMarkup(Loc.GetString(ExaminePinned, ("minutes", minutes)));
        }
        else if (_itemSlots.GetItemOrNull(ent.Owner, ent.Comp.ChargeSlot) != null)
        {
            args.PushMarkup(Loc.GetString(ExamineLoaded));
        }
    }

    private void Pin(Entity<MooringBuoyComponent> buoy, Entity<MagnetObjectComponent> obj, TimeSpan duration)
    {
        var station = obj.Comp.Station;

        if (obj.Comp.State == MagnetObjectState.Held &&
            TryComp<SalvageMagnetDataComponent>(station, out var data) &&
            data.ActiveEntities?.Remove(obj) == true)
        {
            // The magnet ends its hold on its next update, which frees it and lets the other pieces drift.
            data.EndTime = TimeSpan.Zero;
            data.NextOffer = _timing.CurTime;
        }

        obj.Comp.State = MagnetObjectState.Moored;
        obj.Comp.Buoy = buoy;
        Dirty(obj);

        buoy.Comp.Grid = obj;
        buoy.Comp.PinnedAt = _timing.CurTime;
        buoy.Comp.PinnedUntil = _timing.CurTime + duration;
        buoy.Comp.LowTimeWarned = false;
        _itemSlots.SetLock(buoy.Owner, buoy.Comp.ChargeSlot, true);
        MoveRam(buoy, buoy.Comp.DriveTime, buoy.Comp.DriveSound);

        if (TryComp<SalvageMagnetDriftComponent>(station, out var drift))
        {
            drift.MooredObject = obj;
            Dirty(station, drift);
        }

        if (TryComp<PhysicsComponent>(obj, out var body))
        {
            _physics.SetLinearVelocity(obj, Vector2.Zero, body: body);
            _physics.SetAngularVelocity(obj, 0f, body: body);
        }

        _popup.PopupEntity(Loc.GetString(PinnedPopup), buoy);
        _adminLog.Add(LogType.Anchor, LogImpact.Low,
            $"Salvage magnet object {ToPrettyString(obj):entity} was pinned by {ToPrettyString(buoy):entity} for {duration}");
    }

    private void UpdateBuoys(TimeSpan now)
    {
        _expired.Clear();
        var query = EntityQueryEnumerator<MooringBuoyComponent>();

        while (query.MoveNext(out var uid, out var buoy))
        {
            if (buoy.Grid is not { } grid)
                continue;

            if (now >= buoy.PinnedUntil)
            {
                _expired.Add(grid);
                continue;
            }

            if (buoy.LowTimeWarned || buoy.PinnedUntil - now > buoy.LowTimeWarning)
                continue;

            buoy.LowTimeWarned = true;

            if (_objectQuery.TryComp(grid, out var obj))
                AnnounceToSupply(obj.Station, LowTimeAnnouncement);
        }

        foreach (var grid in _expired)
        {
            if (_objectQuery.TryComp(grid, out var obj) && obj.State == MagnetObjectState.Moored)
                Unmoor((grid, obj));
        }
    }

    private void UpdateMooring()
    {
        if (_mooringChecks.Count == 0)
            return;

        foreach (var grid in _mooringChecks)
        {
            if (TerminatingOrDeleted(grid) ||
                !_objectQuery.TryComp(grid, out var obj) ||
                obj.State != MagnetObjectState.Moored)
            {
                continue;
            }

            if (obj.Buoy is { } buoy &&
                !TerminatingOrDeleted(buoy) &&
                Transform(buoy) is { Anchored: true } buoyXform &&
                buoyXform.GridUid == grid)
            {
                continue;
            }

            Unmoor((grid, obj));
        }

        _mooringChecks.Clear();
    }

    private void Unmoor(Entity<MagnetObjectComponent> ent)
    {
        ReleaseBuoy(ent.Comp.Buoy);

        if (TryComp<SalvageMagnetDriftComponent>(ent.Comp.Station, out var drift) && drift.MooredObject == ent.Owner)
        {
            drift.MooredObject = null;
            Dirty(ent.Comp.Station, drift);
        }

        StartDrift(ent);
        AnnounceToSupply(ent.Comp.Station, UnmooredAnnouncement);

        _adminLog.Add(LogType.Anchor, LogImpact.Low, $"Salvage magnet object {ToPrettyString(ent):entity} lost its space buoy and drifts away");
    }

    private void ReleaseBuoy(EntityUid? buoy)
    {
        if (TerminatingOrDeleted(buoy) || !TryComp<MooringBuoyComponent>(buoy, out var comp))
            return;

        comp.Grid = null;
        comp.LowTimeWarned = false;
        _itemSlots.SetLock(buoy.Value, comp.ChargeSlot, false);
        MoveRam((buoy.Value, comp), comp.CockTime, comp.CockSound);
    }

    private void MoveRam(Entity<MooringBuoyComponent> buoy, TimeSpan duration, SoundSpecifier sound)
    {
        buoy.Comp.RamStopsAt = _timing.CurTime + duration;
        _movingRams.Add(buoy);
        _audio.PlayPvs(sound, buoy);
        UpdateBuoyVisuals(buoy);
    }

    private void UpdateRams(TimeSpan now)
    {
        if (_movingRams.Count == 0)
            return;

        _stoppedRams.Clear();
        foreach (var uid in _movingRams)
        {
            if (!TryComp<MooringBuoyComponent>(uid, out var buoy) || now >= buoy.RamStopsAt)
                _stoppedRams.Add(uid);
        }

        foreach (var uid in _stoppedRams)
        {
            _movingRams.Remove(uid);
            if (TryComp<MooringBuoyComponent>(uid, out var buoy))
                UpdateBuoyVisuals((uid, buoy));
        }
    }

    private void UpdateBuoyVisuals(Entity<MooringBuoyComponent> buoy)
    {
        var ramMoving = _timing.CurTime < buoy.Comp.RamStopsAt;
        var state = buoy.Comp.Grid != null
            ? ramMoving ? MooringBuoyState.Driving : MooringBuoyState.Pinned
            : ramMoving ? MooringBuoyState.Cocking : MooringBuoyState.Idle;

        _appearance.SetData(buoy, MooringBuoyVisuals.State, state);
    }

    /// <summary>
    /// After a pinned object splits, only the piece with the buoy on it stays. The rest drifts away.
    /// </summary>
    private void KeepBuoyPieceMoored(Entity<MagnetObjectComponent> ent, EntityUid[] newGrids)
    {
        if (ent.Comp.Buoy is not { } buoy || Transform(buoy).GridUid is not { } buoyGrid)
            return;

        var brokeOff = false;
        foreach (var grid in newGrids)
        {
            var piece = _objectQuery.Comp(grid);

            if (grid != buoyGrid)
            {
                StartDrift((grid, piece));
                brokeOff = true;
                continue;
            }

            piece.Buoy = buoy;
            Comp<MooringBuoyComponent>(buoy).Grid = grid;

            if (TryComp<SalvageMagnetDriftComponent>(ent.Comp.Station, out var drift))
            {
                drift.MooredObject = grid;
                Dirty(ent.Comp.Station, drift);
            }
        }

        if (buoyGrid != ent.Owner && Array.IndexOf(newGrids, buoyGrid) >= 0)
        {
            StartDrift(ent);
            brokeOff = true;
        }

        if (brokeOff)
            AnnounceToSupply(ent.Comp.Station, BrokeOffAnnouncement);
    }

    private void AnnounceToSupply(EntityUid station, LocId message)
    {
        if (GetMagnet(station) is { } magnet)
            _radio.SendRadioMessage(magnet, Loc.GetString(message), SupplyChannel, magnet);
    }

    private EntityUid? GetMagnet(EntityUid station)
    {
        var query = EntityQueryEnumerator<SalvageMagnetComponent, TransformComponent>();

        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (_station.GetOwningStation(uid, xform) == station)
                return uid;
        }

        return null;
    }
}

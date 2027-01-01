using System.Linq;
using Content.Server._Polonium.Audio;
using Content.Shared._Polonium.Audio;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.Audio;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.GameTicking;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator.Colossus;

/// <summary>
/// Plants the beacon of the colossus and runs its countdown.
/// </summary>
public sealed partial class ReplicatorColossusBeaconSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AudioPreloadSystem _audioPreload = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private ReplicatorColossusSystem _colossus = default!;
    [Dependency] private ReplicatorConversionSystem _conversion = default!;
    [Dependency] private SharedAmbientSoundSystem _ambientSound = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPointLightSystem _pointLight = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TurfSystem _turf = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorColossusAssimilationComponent, ReplicatorColossusBeaconActionEvent>(OnBeaconAction);
        SubscribeLocalEvent<ReplicatorColossusAssimilationComponent, ReplicatorColossusBeaconDoAfterEvent>(OnBeaconDoAfter);
        SubscribeLocalEvent<ReplicatorColossusAssimilationComponent, MobStateChangedEvent>(OnMobStateChanged);

        SubscribeLocalEvent<ReplicatorColossusBeaconComponent, DamageChangedEvent>(OnDamaged);
        SubscribeLocalEvent<ReplicatorColossusBeaconComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<ReplicatorColossusBeaconComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ReplicatorColossusBeaconComponent, ExaminedEvent>(OnExamined);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var beacons = EntityQueryEnumerator<ReplicatorColossusBeaconComponent>();
        while (beacons.MoveNext(out var uid, out var beacon))
        {
            if (beacon.Released)
                continue;

            if (!beacon.Ready)
                UpdateCharge((uid, beacon), beacon.ReadyTime - now);
            else if (beacon.ReleaseTime is not { } release)
                TryLink((uid, beacon));
            else if (now >= release)
                Release((uid, beacon));
        }

        var disarmed = EntityQueryEnumerator<ReplicatorColossusDisarmedComponent>();
        while (disarmed.MoveNext(out var uid, out var comp))
        {
            if (now < comp.EndTime)
                continue;

            RemCompDeferred(uid, comp);
            _popup.PopupEntity(Loc.GetString("replicator-colossus-rearmed"), uid, uid, PopupType.Medium);
        }
    }

    private void OnBeaconAction(Entity<ReplicatorColossusAssimilationComponent> ent, ref ReplicatorColossusBeaconActionEvent args)
    {
        if (args.Handled || !TryGetSite(ent, args.Target, out var location))
            return;

        var doAfter = new DoAfterArgs(EntityManager, ent, ent.Comp.BeaconDelay,
            new ReplicatorColossusBeaconDoAfterEvent(GetNetCoordinates(location)), ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            DamageThreshold = ent.Comp.BeaconDamageThreshold,
            NeedHand = false,
        };

        args.Handled = _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnBeaconDoAfter(Entity<ReplicatorColossusAssimilationComponent> ent, ref ReplicatorColossusBeaconDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!TryGetSite(ent, GetCoordinates(args.Location), out var location))
            return;

        var beacon = SpawnAttachedTo(ent.Comp.Beacon, location);
        var comp = EnsureComp<ReplicatorColossusBeaconComponent>(beacon);
        comp.Colossus = ent;
        comp.ReadyTime = _timing.CurTime + comp.ChargeTime;
        ent.Comp.BeaconEntity = beacon;
        _appearance.SetData(beacon, ReplicatorColossusBeaconVisuals.Stage, comp.Stage);
        _audio.PlayPvs(comp.DeploySound, beacon);

        if (comp.Music is { } music)
            comp.ResolvedMusic = _audioPreload.Preload(music, GetMusicFilter(), PreloadAudioKind.StationEventMusic);

        _colossus.Announce(Loc.GetString("replicator-colossus-beacon-announcement",
            ("location", _colossus.GetLocation(beacon)),
            ("minutes", (int) Math.Ceiling(comp.ChargeTime.TotalMinutes))));
    }

    private bool TryGetSite(Entity<ReplicatorColossusAssimilationComponent> ent, EntityCoordinates target, out EntityCoordinates location)
    {
        location = default;

        if (GetSiteBlocker(ent, target, out var tile) is { } blocker)
        {
            _popup.PopupEntity(Loc.GetString(blocker), ent, ent, PopupType.SmallCaution);
            return false;
        }

        location = _turf.GetTileCenter(tile);
        return true;
    }

    private LocId? GetSiteBlocker(Entity<ReplicatorColossusAssimilationComponent> ent, EntityCoordinates target, out TileRef tile)
    {
        tile = default;

        if (Exists(ent.Comp.BeaconEntity) && !TerminatingOrDeleted(ent.Comp.BeaconEntity))
            return "replicator-colossus-beacon-fail-exists";

        if (!_conversion.TryGetFloor(target, out _, out tile))
            return "replicator-construction-fail-no-floor";

        if (!_conversion.IsHiveFloor(ent.Owner, tile))
            return "replicator-construction-fail-not-hive-floor";

        if (_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
            return "replicator-construction-fail-occupied";

        return null;
    }

    private void OnMobStateChanged(Entity<ReplicatorColossusAssimilationComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || ent.Comp.BeaconEntity is not { } beacon)
            return;

        if (TryComp<ReplicatorColossusBeaconComponent>(beacon, out var comp))
            EndLink((beacon, comp), disarm: false);

        QueueDel(beacon);
    }

    private void UpdateCharge(Entity<ReplicatorColossusBeaconComponent> ent, TimeSpan left)
    {
        if (left <= TimeSpan.Zero)
        {
            FinishCharge(ent);
            return;
        }

        if (!ent.Comp.MusicStarted && left <= ent.Comp.MusicLead)
            StartMusic(ent);

        var stage = Math.Clamp((int) ((1 - left / ent.Comp.ChargeTime) * ent.Comp.Stages), 0, ent.Comp.Stages - 1);
        if (stage != ent.Comp.Stage)
        {
            ent.Comp.Stage = stage;
            _appearance.SetData(ent, ReplicatorColossusBeaconVisuals.Stage, stage);

            if (ent.Comp.StageSound is { } sound)
                _audio.PlayPvs(sound, ent, sound.Params.WithPitchScale(1f + stage * ent.Comp.StagePitchStep));
        }

        if (ent.Comp.WarningsGiven >= ent.Comp.Warnings.Count || left > ent.Comp.Warnings[ent.Comp.WarningsGiven])
            return;

        ent.Comp.WarningsGiven++;
        _colossus.Announce(Loc.GetString("replicator-colossus-beacon-warning",
            ("location", _colossus.GetLocation(ent)),
            ("minutes", (int) Math.Ceiling(left.TotalMinutes))));
    }

    private void FinishCharge(Entity<ReplicatorColossusBeaconComponent> ent)
    {
        ent.Comp.Ready = true;
        _appearance.SetData(ent, ReplicatorColossusBeaconVisuals.State, ReplicatorColossusBeaconState.Ready);

        if (_pointLight.TryGetLight(ent, out var light))
            ent.Comp.ChargingLightColor ??= light.Color;

        _pointLight.SetColor(ent, ent.Comp.ReadyLightColor);
        _audio.PlayPvs(ent.Comp.ReadySound, ent);

        if (ent.Comp.ReadyAmbience is { } ambience)
        {
            ent.Comp.ChargingAmbience ??= CompOrNull<AmbientSoundComponent>(ent)?.Sound;
            _ambientSound.SetSound(ent, ambience);
        }

        _colossus.Announce(Loc.GetString("replicator-colossus-beacon-ready-announcement", ("location", _colossus.GetLocation(ent))));

        if (ent.Comp.Colossus is { } colossus && !TerminatingOrDeleted(colossus))
            _popup.PopupEntity(Loc.GetString("replicator-colossus-beacon-ready"), colossus, colossus, PopupType.Large);
    }

    private void StartMusic(Entity<ReplicatorColossusBeaconComponent> ent)
    {
        if (ent.Comp.Music is not { } music)
            return;

        ent.Comp.MusicStarted = true;

        var filter = GetMusicFilter();
        RaiseNetworkEvent(new StopStationEventMusic(StationEventMusicType.ReplicatorBeacon), filter);
        RaiseNetworkEvent(new StationEventMusicEvent(ent.Comp.ResolvedMusic ?? _audio.ResolveSound(music),
                StationEventMusicType.ReplicatorBeacon,
                music.Params),
            filter);
    }

    private Filter GetMusicFilter()
    {
        return Filter.Empty().AddWhere(_gameTicker.UserHasJoinedGame);
    }

    /// <summary>
    /// Sets the countdown back after a broken release.
    /// </summary>
    private void RollBackCharge(Entity<ReplicatorColossusBeaconComponent> ent)
    {
        var rollback = ent.Comp.InterruptRollback;
        ent.Comp.Ready = false;
        ent.Comp.ReadyTime = _timing.CurTime + rollback;
        ent.Comp.WarningsGiven = ent.Comp.Warnings.Count(warning => warning >= rollback);

        _appearance.SetData(ent, ReplicatorColossusBeaconVisuals.State, ReplicatorColossusBeaconState.Charging);
        if (ent.Comp.ChargingLightColor is { } color)
            _pointLight.SetColor(ent, color);

        if (ent.Comp.ChargingAmbience is { } ambience)
            _ambientSound.SetSound(ent, ambience);

        _colossus.Announce(Loc.GetString("replicator-colossus-assimilate-interrupted-announcement",
            ("location", _colossus.GetLocation(ent)),
            ("minutes", (int) Math.Ceiling(rollback.TotalMinutes))));
    }

    private void OnDestruction(Entity<ReplicatorColossusBeaconComponent> ent, ref DestructionEventArgs args)
    {
        _colossus.Announce(Loc.GetString("replicator-colossus-beacon-destroyed-announcement"));

        if (ent.Comp.Colossus is { } colossus && !TerminatingOrDeleted(colossus))
            _popup.PopupEntity(Loc.GetString("replicator-colossus-beacon-lost"), colossus, colossus, PopupType.LargeCaution);
    }

    private void OnShutdown(Entity<ReplicatorColossusBeaconComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.ReleaseTime != null)
            EndLink(ent, disarm: true);

        if (ent.Comp.MusicStarted)
            RaiseNetworkEvent(new StopStationEventMusic(StationEventMusicType.ReplicatorBeacon), Filter.Broadcast());
    }

    private void OnExamined(Entity<ReplicatorColossusBeaconComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Ready)
        {
            args.PushMarkup(Loc.GetString("replicator-colossus-beacon-examine-ready"));
            return;
        }

        var left = ent.Comp.ReadyTime - _timing.CurTime;
        if (left < TimeSpan.Zero)
            left = TimeSpan.Zero;

        args.PushMarkup(Loc.GetString("replicator-colossus-beacon-examine-charging", ("time", left.ToString(@"mm\:ss"))));
    }
}

using Content.Server.Chat.Systems;
using Content.Server.Destructible;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Nuke;
using Content.Server.RoundEnd;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.AlertLevel;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.GameTicking;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Pinpointer;
using Content.Shared.Station.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Replicator.Colossus;

/// <summary>
/// Brings the colossus into the round, takes it out of it and tells how the fight against it ended.
/// </summary>
public sealed partial class ReplicatorColossusSystem : EntitySystem
{
    private static readonly ProtoId<DamageTypePrototype> NukeDamageType = "Heat";

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private AlertLevelSystem _alertLevel = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private NavMapSystem _navMap = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StationSystem _station = default!;

    private bool _assimilated;
    private bool _colossusDestroyed;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorColossusComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ReplicatorColossusComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<NukeExplodedEvent>(OnNukeExploded);
        SubscribeLocalEvent<RoundEndTextAppendEvent>(OnRoundEndText);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        InitializeLaunch();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        UpdateLaunch();
    }

    private void OnMapInit(Entity<ReplicatorColossusComponent> ent, ref MapInitEvent args)
    {
        // Destruction thresholds merge down the prototype chain, so the regular replicators' one cannot be cleared there.
        RemComp<DestructibleComponent>(ent);
    }

    private void OnMobStateChanged(Entity<ReplicatorColossusComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        _colossusDestroyed = true;

        var xform = Transform(ent);
        var wreck = SpawnAttachedTo(ent.Comp.Wreck, xform.Coordinates);
        _transform.SetLocalRotation(wreck, xform.LocalRotation);

        _explosion.QueueExplosion(_transform.GetMapCoordinates(ent, xform),
            ent.Comp.Explosion,
            ent.Comp.ExplosionIntensity,
            ent.Comp.ExplosionSlope,
            ent.Comp.ExplosionMaxTileIntensity,
            ent,
            canCreateVacuum: false);

        Announce(Loc.GetString(ent.Comp.DefeatAnnouncement), playSound: false);

        if (_station.GetOwningStation(ent.Owner, xform) is { } station
            && _alertLevel.TryGetLevel(station, out var level)
            && level == ent.Comp.AlertLevel)
        {
            _alertLevel.SetLevel(station, ent.Comp.DefeatAlertLevel, force: true, locked: false);
        }

        QueueDel(ent);
    }

    private void OnNukeExploded(NukeExplodedEvent args)
    {
        if (args.OwningStation is not { } grid)
            return;

        var station = _station.GetOwningStation(grid);
        var query = EntityQueryEnumerator<ReplicatorColossusComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid is not { } colossusGrid
                || colossusGrid != grid && (station == null || _station.GetOwningStation(colossusGrid) != station)
                || _mobState.IsDead(uid))
                continue;

            if (_mobThreshold.TryGetThresholdForState(uid, MobState.Dead, out var deadAt))
            {
                var damage = new DamageSpecifier();
                damage.DamageDict[NukeDamageType] = deadAt.Value - _damageable.GetTotalDamage(uid) + 1;
                _damageable.ChangeDamage(uid, damage, ignoreResistances: true, ignoreGlobalModifiers: true);
            }

            if (!_mobState.IsDead(uid))
                _mobState.ChangeMobState(uid, MobState.Dead);
        }
    }

    private void OnRoundEndText(ref RoundEndTextAppendEvent args)
    {
        if (_assimilated)
            args.AddLine(Loc.GetString("replicator-round-end-assimilated"));
        else if (_colossusDestroyed)
            args.AddLine(Loc.GetString("replicator-round-end-colossus-destroyed"));
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _assimilated = false;
        _colossusDestroyed = false;
    }

    /// <summary>
    /// Ends the round with the hive's victory.
    /// </summary>
    public void EndRoundAssimilated()
    {
        _assimilated = true;
        _roundEnd.EndRound();
    }

    /// <summary>
    /// Warns the station about the colossus in the name of Central Command.
    /// </summary>
    public void Announce(string message, bool playSound = true, bool centComAnnouncement = false)
    {
        _chat.DispatchGlobalAnnouncement(message,
            Loc.GetString("comms-console-announcement-title-centcom"),
            playSound: playSound,
            colorOverride: Color.Red,
            centComAnnouncement: centComAnnouncement);
    }

    /// <summary>
    /// Describes where the entity is for an announcement.
    /// </summary>
    public string GetLocation(EntityUid uid)
    {
        return FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString(uid));
    }
}

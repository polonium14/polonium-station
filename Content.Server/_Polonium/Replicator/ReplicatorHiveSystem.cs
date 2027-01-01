using Content.Server.Destructible;
using Content.Server.Materials;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Impstation.SpawnedFromTracker;
using Content.Shared._Polonium.Lathe;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Destructible;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.Examine;
using Content.Shared.Lathe;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Popups;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Runs the economy and the population of the hive that lives around a nest.
/// </summary>
public sealed partial class ReplicatorHiveSystem : SharedReplicatorHiveSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MaterialStorageSystem _materialStorage = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private readonly HashSet<Entity<ReplicatorComponent>> _replicators = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorHiveComponent, ReplicatorNestLevelUpEvent>(OnLevelUp);
        SubscribeLocalEvent<ReplicatorHiveComponent, DestructionEventArgs>(OnDestruction);
        SubscribeLocalEvent<ReplicatorHiveComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ReplicatorHiveComponent, LatheQueueAttemptEvent>(OnQueueAttempt);
        SubscribeLocalEvent<ReplicatorHiveComponent, LatheGetResultEvent>(OnLatheResult);

        SubscribeLocalEvent<ReplicatorNestPrintComponent, EntGotInsertedIntoContainerMessage>(OnPrintInserted);
        SubscribeLocalEvent<ReplicatorNestPrintComponent, PullStartedMessage>(OnPrintPulled);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ReplicatorHiveComponent, ReplicatorNestComponent>();
        while (query.MoveNext(out var uid, out var hive, out var nest))
        {
            if (now >= hive.NextQueenCheck)
            {
                hive.NextQueenCheck = now + hive.QueenCheckInterval;
                UpdateQueenRespawn((uid, hive, nest));
            }

            if (now >= hive.NextHeal)
            {
                hive.NextHeal = now + hive.HealInterval;
                HealReplicators((uid, hive));
            }
        }
    }

    private void HealReplicators(Entity<ReplicatorHiveComponent> ent)
    {
        _replicators.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.HealRange, _replicators);
        foreach (var replicator in _replicators)
        {
            if (replicator.Comp.MyNest == ent.Owner
                && !HasComp<ReplicatorColossusComponent>(replicator)
                && _mobState.IsAlive(replicator))
            {
                _damageable.TryChangeDamage(replicator.Owner, ent.Comp.Heal, true, false);
            }
        }
    }

    private void UpdateQueenRespawn(Entity<ReplicatorHiveComponent, ReplicatorNestComponent> ent)
    {
        if (!IsAbandoned((ent, ent.Comp2)))
        {
            ent.Comp1.QueenDueAt = null;
            return;
        }

        var now = _timing.CurTime;
        ent.Comp1.QueenDueAt ??= now + ent.Comp1.QueenRespawnDelay;
        if (now < ent.Comp1.QueenDueAt)
            return;

        ent.Comp1.QueenDueAt = null;

        var spawner = SpawnAttachedTo(ent.Comp1.QueenSpawner, Transform(ent).Coordinates);
        EnsureComp<SpawnedFromTrackerComponent>(spawner).SpawnedFrom = ent;
        ent.Comp2.UnclaimedSpawners.Add(spawner);
    }

    private bool IsAbandoned(Entity<ReplicatorNestComponent> ent)
    {
        foreach (var spawner in ent.Comp.UnclaimedSpawners)
        {
            if (!TerminatingOrDeleted(spawner))
                return false;
        }

        var query = EntityQueryEnumerator<ReplicatorComponent>();
        while (query.MoveNext(out var uid, out var replicator))
        {
            if (replicator.MyNest == ent.Owner && !TerminatingOrDeleted(uid) && !_mobState.IsDead(uid))
                return false;
        }

        return true;
    }

    private void OnLevelUp(Entity<ReplicatorHiveComponent> ent, ref ReplicatorNestLevelUpEvent args)
    {
        if (!TryComp<ReplicatorNestComponent>(ent, out var nest))
            return;

        if (args.Level <= nest.EndgameLevel && TryComp<DestructibleComponent>(ent, out var destructible))
        {
            foreach (var threshold in destructible.Thresholds)
            {
                if (threshold.Trigger is DamageTrigger trigger)
                    trigger.Damage *= ent.Comp.HealthGrowth;
            }
        }

        var unlocked = new List<string>();
        foreach (var structure in ProtoMan.EnumeratePrototypes<ReplicatorStructurePrototype>())
        {
            if (structure.MinNestLevel == args.Level)
                unlocked.Add(ProtoMan.Index(structure.Entity).Name);
        }

        if (unlocked.Count == 0)
            return;

        NotifyHive(nest, Loc.GetString("replicator-hive-unlocked",
            ("level", args.Level),
            ("structures", string.Join(", ", unlocked))));
    }

    private void OnDestruction(Entity<ReplicatorHiveComponent> ent, ref DestructionEventArgs args)
    {
        var spill = (int) (GetBudget(ent) * ent.Comp.SpillFraction);
        if (spill > 0)
            _materialStorage.SpawnMultipleFromMaterial(spill, ent.Comp.Material, Transform(ent).Coordinates);
    }

    private void OnExamined(Entity<ReplicatorHiveComponent> ent, ref ExaminedEvent args)
    {
        if (!HasComp<ReplicatorComponent>(args.Examiner) || !TryComp<ReplicatorNestComponent>(ent, out var nest))
            return;

        args.PushMarkup(Loc.GetString("replicator-hive-examine",
            ("budget", ToSheets(GetBudget(ent))),
            ("reserve", ToSheets(ent.Comp.WithdrawReserve)),
            ("level", nest.CurrentLevel)));
    }

    private void OnQueueAttempt(Entity<ReplicatorHiveComponent> ent, ref LatheQueueAttemptEvent args)
    {
        if (!args.Recipe.Materials.TryGetValue(ent.Comp.Material, out var perItem)
            || GetBudget(ent) - perItem * args.Quantity >= ent.Comp.WithdrawReserve)
            return;

        args.Cancelled = true;
        _popup.PopupEntity(Loc.GetString("replicator-hive-withdraw-reserve", ("reserve", ToSheets(ent.Comp.WithdrawReserve))),
            ent, args.Actor, PopupType.SmallCaution);
    }

    private void OnLatheResult(Entity<ReplicatorHiveComponent> ent, ref LatheGetResultEvent args)
    {
        EnsureComp<ReplicatorNestPrintComponent>(args.ResultItem);
    }

    private void OnPrintInserted(Entity<ReplicatorNestPrintComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        RemCompDeferred(ent, ent.Comp);
    }

    private void OnPrintPulled(Entity<ReplicatorNestPrintComponent> ent, ref PullStartedMessage args)
    {
        RemCompDeferred(ent, ent.Comp);
    }
}

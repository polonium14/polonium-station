using Content.Server._Polonium.Lathe;
using Content.Server._Polonium.Replicator.Components;
using Content.Server.Lathe.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Impstation.SpawnedFromTracker;
using Content.Shared._Polonium.Lathe;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.CCVar;
using Content.Shared.Examine;
using Content.Shared.Lathe;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Turns shells printed by the fabricator into ghost roles of the hive, up to its population limit.
/// </summary>
public sealed partial class ReplicatorFabricatorSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ReplicatorConstructionSystem _construction = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorFabricatorComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ReplicatorFabricatorComponent, LatheQueueAttemptEvent>(OnQueueAttempt);
        SubscribeLocalEvent<ReplicatorFabricatorComponent, LatheStartPrintingEvent>(OnStartPrinting);
        SubscribeLocalEvent<ReplicatorFabricatorComponent, LatheGetResultEvent>(OnLatheResult);
        SubscribeLocalEvent<ReplicatorFabricatorComponent, LatheRunEndedEvent>(OnRunEnded);
        SubscribeLocalEvent<ReplicatorFabricatorComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ReplicatorShellComponent, ComponentShutdown>(OnShellShutdown);
    }

    private void OnMapInit(Entity<ReplicatorFabricatorComponent> ent, ref MapInitEvent args)
    {
        UpdateAppearance(ent);
    }

    private void OnQueueAttempt(Entity<ReplicatorFabricatorComponent> ent, ref LatheQueueAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        if (!_hive.TryGetHive(args.Actor, out var hive))
        {
            _popup.PopupEntity(Loc.GetString("replicator-construction-fail-no-nest"), ent, args.Actor, PopupType.SmallCaution);
            args.Cancelled = true;
            return;
        }

        var limit = GetHiveLimit(hive);
        if (CountHive((hive, hive.Comp2)) + args.Quantity > limit)
        {
            _popup.PopupEntity(Loc.GetString("replicator-fabricator-limit", ("limit", limit)), ent, args.Actor, PopupType.SmallCaution);
            args.Cancelled = true;
            return;
        }

        ent.Comp.Nest = hive;
    }

    private void OnStartPrinting(Entity<ReplicatorFabricatorComponent> ent, ref LatheStartPrintingEvent args)
    {
        UpdateAppearance(ent);
    }

    private void OnRunEnded(Entity<ReplicatorFabricatorComponent> ent, ref LatheRunEndedEvent args)
    {
        UpdateAppearance(ent);
    }

    private void OnLatheResult(Entity<ReplicatorFabricatorComponent> ent, ref LatheGetResultEvent args)
    {
        var shell = args.ResultItem;

        if (ent.Comp.Nest is not { } nest || TerminatingOrDeleted(nest) || !TryComp<ReplicatorNestComponent>(nest, out var nestComp))
        {
            QueueDel(shell);
            return;
        }

        if (_construction.TryGetHatch(ent, 0, out var hatch))
            _transform.SetCoordinates(shell, hatch);

        EnsureComp<SpawnedFromTrackerComponent>(shell).SpawnedFrom = nest;
        nestComp.UnclaimedSpawners.Add(shell);

        EnsureComp<ReplicatorShellComponent>(shell).Machine = ent;
        ent.Comp.WaitingShells.Add(shell);
        _audio.PlayPvs(ent.Comp.FinishSound, ent);
    }

    private void OnShellShutdown(Entity<ReplicatorShellComponent> ent, ref ComponentShutdown args)
    {
        if (!TryComp<ReplicatorFabricatorComponent>(ent.Comp.Machine, out var fabricator) || TerminatingOrDeleted(ent.Comp.Machine))
            return;

        fabricator.WaitingShells.Remove(ent);
        UpdateAppearance((ent.Comp.Machine.Value, fabricator));
    }

    private void OnExamined(Entity<ReplicatorFabricatorComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (IsWorking(ent) && TryComp<LatheProducingComponent>(ent, out var producing))
        {
            var left = producing.StartTime + producing.ProductionLength - _timing.CurTime;
            args.PushMarkup(Loc.GetString("replicator-fabricator-examine-working",
                ("seconds", Math.Max(0, (int) Math.Ceiling(left.TotalSeconds)))));
            return;
        }

        args.PushMarkup(Loc.GetString(ent.Comp.WaitingShells.Count > 0
            ? "replicator-fabricator-examine-ready"
            : "replicator-fabricator-examine-idle"));
    }

    private void UpdateAppearance(Entity<ReplicatorFabricatorComponent> ent)
    {
        var state = IsWorking(ent)
            ? ReplicatorFabricatorState.Working
            : ent.Comp.WaitingShells.Count > 0
                ? ReplicatorFabricatorState.Ready
                : ReplicatorFabricatorState.Idle;

        _appearance.SetData(ent, ReplicatorFabricatorVisuals.State, state);
    }

    private bool IsWorking(EntityUid uid)
    {
        return TryComp<LatheComponent>(uid, out var lathe) && lathe.CurrentRecipe != null;
    }

    private int GetHiveLimit(ReplicatorHiveComponent hive)
    {
        if (_cfg.GetCVar(CCVars.ReplicatorIgnorePlayerCount))
            return hive.MaxReplicators;

        var perPlayers = hive.PlayersPerReplicator > 0 ? _player.PlayerCount / hive.PlayersPerReplicator : 0;
        return Math.Clamp(perPlayers, hive.MinReplicators, hive.MaxReplicators);
    }

    /// <summary>
    /// Counts the living members of the hive together with the shells that wait for a player or are still being made.
    /// </summary>
    private int CountHive(Entity<ReplicatorNestComponent> nest)
    {
        var count = 0;

        foreach (var minion in nest.Comp.SpawnedMinions)
        {
            if (!TerminatingOrDeleted(minion) && !_mobState.IsDead(minion))
                count++;
        }

        foreach (var shell in nest.Comp.UnclaimedSpawners)
        {
            if (!TerminatingOrDeleted(shell))
                count++;
        }

        var query = EntityQueryEnumerator<ReplicatorFabricatorComponent, LatheComponent>();
        while (query.MoveNext(out var fabricator, out var lathe))
        {
            if (fabricator.Nest != nest.Owner)
                continue;

            if (lathe.CurrentRecipe != null)
                count++;

            foreach (var batch in lathe.Queue)
            {
                count += batch.ItemsRequested - batch.ItemsPrinted;
            }
        }

        return count;
    }
}

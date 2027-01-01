using System.Numerics;
using Content.Server._Polonium.Replicator.Components;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Impstation.SpawnedFromTracker;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Colossus;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.GameTicking;
using Content.Shared.Interaction;
using Content.Shared.Lathe;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Replicator.Colossus;

/// <summary>
/// Lets a hive build one foundry a round, assemble a colossus in it and call a player into the machine.
/// </summary>
public sealed partial class ReplicatorColossusFoundrySystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> PartTag = "ReplicatorColossusPart";

    private static readonly SpriteSpecifier InitializeIcon =
        new SpriteSpecifier.Rsi(new ResPath("/Textures/_Polonium/Interface/Actions/replicator_colossus.rsi"), "initialize");

    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private ReplicatorColossusSystem _colossus = default!;
    [Dependency] private ReplicatorConstructionSystem _construction = default!;
    [Dependency] private ReplicatorConversionSystem _conversion = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    private bool _builtThisRound;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorBuildAttemptEvent>(OnBuildAttempt);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, ReplicatorColossusInsertPartDoAfterEvent>(OnInsertDoAfter);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<ReplicatorColossusFoundryComponent, LatheGetResultEvent>(OnLatheResult);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        _builtThisRound = false;
    }

    private void OnBuildAttempt(ref ReplicatorBuildAttemptEvent args)
    {
        if (args.FailReason != null
            || !ProtoMan.Index(args.Prototype).TryComp<ReplicatorColossusFoundryComponent>(out var foundry, _factory))
            return;

        if (_builtThisRound)
            args.FailReason = Loc.GetString("replicator-colossus-foundry-fail-built");
        else if (!_hive.TryGetHive(args.User, out var hive) || hive.Comp2.CurrentLevel < foundry.RequiredNestLevel)
            args.FailReason = Loc.GetString("replicator-colossus-foundry-fail-level", ("level", foundry.RequiredNestLevel));
        else
            args.FailReason = GetRoomBlocker(args.User, args.Location, foundry);
    }

    private string? GetRoomBlocker(EntityUid user, EntityCoordinates location, ReplicatorColossusFoundryComponent foundry)
    {
        var floorSize = foundry.RoomRadius * 2 + 1;
        var footprintSize = foundry.FootprintRadius * 2 + 1;

        if (_transform.GetGrid(location) is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return Loc.GetString("replicator-colossus-foundry-fail-floor", ("size", floorSize));

        var center = _map.TileIndicesFor(gridUid, grid, location);
        for (var x = -foundry.RoomRadius; x <= foundry.RoomRadius; x++)
        {
            for (var y = -foundry.RoomRadius; y <= foundry.RoomRadius; y++)
            {
                if (!_map.TryGetTileRef(gridUid, grid, center + new Vector2i(x, y), out var tile) || _turf.IsSpace(tile))
                    return Loc.GetString("replicator-colossus-foundry-fail-floor", ("size", floorSize));
            }
        }

        for (var x = -foundry.FootprintRadius; x <= foundry.FootprintRadius; x++)
        {
            for (var y = -foundry.FootprintRadius; y <= foundry.FootprintRadius; y++)
            {
                if (!_map.TryGetTileRef(gridUid, grid, center + new Vector2i(x, y), out var tile))
                    continue;

                if (_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
                    return Loc.GetString("replicator-colossus-foundry-fail-blocked", ("size", footprintSize));

                if (!_conversion.IsHiveFloor(user, tile))
                    return Loc.GetString("replicator-colossus-foundry-fail-hive-floor", ("size", footprintSize));
            }
        }

        _mobs.Clear();
        _lookup.GetEntitiesInRange(location, foundry.FootprintRadius + 0.5f, _mobs);
        foreach (var mob in _mobs)
        {
            if (!_mobState.IsDead(mob, mob.Comp) && !HasComp<ReplicatorComponent>(mob))
                return Loc.GetString("replicator-colossus-foundry-fail-mob");
        }

        return null;
    }

    private void OnMapInit(Entity<ReplicatorColossusFoundryComponent> ent, ref MapInitEvent args)
    {
        _builtThisRound = true;
        UpdateAppearance(ent);
    }

    private void OnShutdown(Entity<ReplicatorColossusFoundryComponent> ent, ref ComponentShutdown args)
    {
        QueueDel(ent.Comp.WaitingSpawner);
    }

    private void OnInteractUsing(Entity<ReplicatorColossusFoundryComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !_tag.HasTag(args.Used, PartTag))
            return;

        args.Handled = true;

        if (!HasComp<ReplicatorComponent>(args.User))
        {
            _popup.PopupEntity(Loc.GetString("replicator-colossus-foundry-part-not-replicator"), ent, args.User);
            return;
        }

        if (GetInsertBlocker(ent, args.Used) is { } blocker)
        {
            _popup.PopupEntity(blocker, ent, args.User);
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.InsertTime, new ReplicatorColossusInsertPartDoAfterEvent(),
            ent, target: ent, used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnInsertDoAfter(Entity<ReplicatorColossusFoundryComponent> ent, ref ReplicatorColossusInsertPartDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Used is not { } used)
            return;

        args.Handled = true;

        if (GetInsertBlocker(ent, used) is { } blocker)
        {
            _popup.PopupEntity(blocker, ent, args.User);
            return;
        }

        QueueDel(used);
        ent.Comp.Stage++;
        UpdateAppearance(ent);

        if (!IsComplete(ent))
        {
            _audio.PlayPvs(ent.Comp.InsertSound, ent);
            return;
        }

        _audio.PlayPvs(ent.Comp.CompleteSound, ent);

        if (_hive.TryGetHive(args.User, out var hive))
            _hive.NotifyHive(hive, Loc.GetString("replicator-colossus-foundry-complete"));

        _colossus.Announce(Loc.GetString(ent.Comp.WarningAnnouncement, ("location", _colossus.GetLocation(ent))), centComAnnouncement: true);
    }

    private string? GetInsertBlocker(Entity<ReplicatorColossusFoundryComponent> ent, EntityUid part)
    {
        if (IsComplete(ent))
            return Loc.GetString("replicator-colossus-foundry-part-complete");

        var next = ent.Comp.Parts[ent.Comp.Stage];
        return Prototype(part)?.ID == next.Id
            ? null
            : Loc.GetString("replicator-colossus-foundry-part-wrong", ("part", ProtoMan.Index(next).Name));
    }

    private void OnGetVerbs(Entity<ReplicatorColossusFoundryComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !HasComp<ReplicatorComponent>(args.User))
            return;

        var user = args.User;
        var blocker = GetInitializeBlocker(ent);
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("replicator-colossus-foundry-verb-initialize"),
            Icon = InitializeIcon,
            Act = () => TryInitialize(ent, user),
            Disabled = blocker != null,
            Message = blocker,
        });
    }

    private string? GetInitializeBlocker(ReplicatorColossusFoundryComponent foundry)
    {
        if (foundry.WaitingSpawner != null)
            return Loc.GetString("replicator-colossus-foundry-awaiting");

        return IsComplete(foundry) ? null : Loc.GetString("replicator-colossus-foundry-incomplete");
    }

    private void TryInitialize(Entity<ReplicatorColossusFoundryComponent> ent, EntityUid user)
    {
        if (GetInitializeBlocker(ent) is { } blocker)
        {
            _popup.PopupEntity(blocker, ent, user);
            return;
        }

        if (!_hive.TryGetHive(user, out var hive, popup: true))
            return;

        var spawner = SpawnAttachedTo(ent.Comp.Spawner, Transform(ent).Coordinates);
        EnsureComp<SpawnedFromTrackerComponent>(spawner).SpawnedFrom = hive;
        EnsureComp<ReplicatorShellComponent>(spawner).Machine = ent;

        ent.Comp.WaitingSpawner = spawner;
        UpdateAppearance(ent);

        _audio.PlayPvs(ent.Comp.InitializeSound, ent);
        _hive.NotifyHive(hive, Loc.GetString("replicator-colossus-foundry-initializing"));
    }

    private void OnExamined(Entity<ReplicatorColossusFoundryComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(ReplicatorColossusFoundryComponent)))
        {
            if (ent.Comp.WaitingSpawner != null)
            {
                args.PushMarkup(Loc.GetString("replicator-colossus-foundry-examine-awaiting"));
                return;
            }

            args.PushMarkup(Loc.GetString("replicator-colossus-foundry-examine-stage",
                ("stage", ent.Comp.Stage),
                ("total", ent.Comp.Parts.Count)));

            if (!IsComplete(ent) && HasComp<ReplicatorComponent>(args.Examiner))
            {
                args.PushMarkup(Loc.GetString("replicator-colossus-foundry-examine-next",
                    ("part", ProtoMan.Index(ent.Comp.Parts[ent.Comp.Stage]).Name)));
            }
        }
    }

    private void OnLatheResult(Entity<ReplicatorColossusFoundryComponent> ent, ref LatheGetResultEvent args)
    {
        if (!_construction.TryGetHatch(ent, ent.Comp.FootprintRadius, out var hatch))
            hatch = Transform(ent).Coordinates.Offset(new Vector2(0, -(ent.Comp.FootprintRadius + 1)));

        _transform.SetCoordinates(args.ResultItem, hatch);
    }

    private void UpdateAppearance(Entity<ReplicatorColossusFoundryComponent> ent)
    {
        var state = ent.Comp.WaitingSpawner != null
            ? ReplicatorColossusFoundryState.Awaiting
            : IsComplete(ent)
                ? ReplicatorColossusFoundryState.Complete
                : ReplicatorColossusFoundryState.Assembling;

        _appearance.SetData(ent, ReplicatorColossusFoundryVisuals.Stage, ent.Comp.Stage);
        _appearance.SetData(ent, ReplicatorColossusFoundryVisuals.State, state);
    }

    private bool IsComplete(ReplicatorColossusFoundryComponent foundry)
    {
        return foundry.Stage >= foundry.Parts.Count;
    }
}

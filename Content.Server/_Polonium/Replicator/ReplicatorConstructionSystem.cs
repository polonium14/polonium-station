using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.DoAfter;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Lets replicators place structures on the floor of the hive.
/// </summary>
public sealed partial class ReplicatorConstructionSystem : EntitySystem
{
    private const float MobSearchRange = 0.45f;

    private static readonly Direction[] HatchDirections = [Direction.South, Direction.East, Direction.West, Direction.North];

    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ReplicatorConversionSystem _conversion = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private ReplicatorModuleSystem _modules = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly List<EntityUid> _anchored = new();
    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorComponent, ReplicatorBuildActionEvent>(OnBuild);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorBuildDoAfterEvent>(OnBuildDoAfter);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorHolowallActionEvent>(OnHolowall);

        SubscribeLocalEvent<ReplicatorBuildMenuComponent, UseInHandEvent>(OnMenuUse);
        SubscribeLocalEvent<ReplicatorBuildMenuComponent, ReplicatorBuildSelectMessage>(OnMenuSelect);
        SubscribeLocalEvent<ReplicatorBuildMenuComponent, AfterInteractEvent>(OnMenuAfterInteract);
    }

    private void OnBuild(Entity<ReplicatorComponent> ent, ref ReplicatorBuildActionEvent args)
    {
        if (args.Handled
            || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true)
            || !CanPlace(ent, args.Prototype, args.Target, out var location)
            || !_hive.CanAfford(hive, args.Cost, ent))
            return;

        var delay = args.Delay * _modules.GetModifiers(ent.Owner).BuildTimeMultiplier;
        if (delay > TimeSpan.Zero)
        {
            args.Handled = TryStartBuild(ent, args.Prototype, args.Cost, delay, args.Effect, location);
            return;
        }

        args.Handled = true;

        if (_hive.TrySpend(hive, args.Cost))
            SpawnAttachedTo(args.Prototype, location);
    }

    private void OnHolowall(Entity<ReplicatorComponent> ent, ref ReplicatorHolowallActionEvent args)
    {
        if (args.Handled || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        if (!_turf.TryGetTileRef(Transform(ent).Coordinates, out var tile)
            || tile.Value.Tile.IsEmpty
            || !TryComp<MapGridComponent>(tile.Value.GridUid, out var grid))
        {
            Fail(ent, Loc.GetString("replicator-construction-fail-no-floor"));
            return;
        }

        _anchored.Clear();
        _map.GetAnchoredEntities((tile.Value.GridUid, grid), tile.Value.GridIndices, _anchored);
        foreach (var uid in _anchored)
        {
            if (Prototype(uid)?.ID != args.Prototype.Id)
                continue;

            Fail(ent, Loc.GetString("replicator-construction-fail-occupied"));
            return;
        }

        if (!_hive.TrySpend(hive, args.Cost, ent))
            return;

        SpawnAttachedTo(args.Prototype, _turf.GetTileCenter(tile.Value));
        args.Handled = true;
    }

    private void OnMenuUse(Entity<ReplicatorBuildMenuComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled || !HasComp<ReplicatorBuilderComponent>(args.User))
            return;

        args.Handled = true;

        if (!_hive.TryGetHive(args.User, out var hive, popup: true))
            return;

        var entries = new List<ReplicatorBuildMenuEntry>();
        foreach (var structure in ProtoMan.EnumeratePrototypes<ReplicatorStructurePrototype>())
        {
            entries.Add(new ReplicatorBuildMenuEntry(structure.ID, GetCost(structure), hive.Comp2.CurrentLevel >= structure.MinNestLevel));
        }

        _ui.SetUiState(ent.Owner, ReplicatorBuildUiKey.Key, new ReplicatorBuildMenuState(entries));
        _ui.TryOpenUi(ent.Owner, ReplicatorBuildUiKey.Key, args.User);
    }

    private void OnMenuSelect(Entity<ReplicatorBuildMenuComponent> ent, ref ReplicatorBuildSelectMessage args)
    {
        if (string.IsNullOrEmpty(args.Structure.Id)
            || !TryComp<ReplicatorBuilderComponent>(args.Actor, out var builder)
            || !ProtoMan.TryIndex(args.Structure, out var structure))
            return;

        builder.Selected = structure.ID;
        _ui.CloseUi(ent.Owner, ReplicatorBuildUiKey.Key, args.Actor);
        _popup.PopupEntity(Loc.GetString("replicator-build-selected", ("structure", ProtoMan.Index(structure.Entity).Name)),
            args.Actor, args.Actor);
    }

    private void OnMenuAfterInteract(Entity<ReplicatorBuildMenuComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled
            || !TryComp<ReplicatorBuilderComponent>(args.User, out var builder)
            || !ProtoMan.TryIndex(builder.Selected, out var structure))
            return;

        args.Handled = true;

        if (!_hive.TryGetHive(args.User, out var hive, popup: true))
            return;

        if (!_transform.InRange(Transform(args.User).Coordinates, args.ClickLocation, structure.Range))
        {
            Fail(args.User, Loc.GetString("replicator-build-fail-range"));
            return;
        }

        if (hive.Comp2.CurrentLevel < structure.MinNestLevel)
        {
            Fail(args.User, Loc.GetString("replicator-build-fail-level", ("level", structure.MinNestLevel)));
            return;
        }

        if (!CanPlace(args.User, structure.Entity, args.ClickLocation, out var location))
            return;

        var cost = GetCost(structure);
        if (!_hive.CanAfford(hive, GetShortfall(ent, cost)))
        {
            Fail(args.User, Loc.GetString("replicator-build-fail-sheets", ("cost", cost)));
            return;
        }

        var delay = structure.Delay * _modules.GetModifiers(args.User).BuildTimeMultiplier;
        TryStartBuild(args.User, structure.Entity, cost, delay, structure.Effect, location, ent, structure.ID);
    }

    private bool TryStartBuild(EntityUid user,
        EntProtoId prototype,
        int cost,
        TimeSpan delay,
        EntProtoId? effectProto,
        EntityCoordinates location,
        EntityUid? sheets = null,
        ProtoId<ReplicatorStructurePrototype>? structure = null)
    {
        EntityUid? effect = effectProto != null ? SpawnAttachedTo(effectProto, location) : null;
        var ev = new ReplicatorBuildDoAfterEvent(GetNetCoordinates(location), prototype, cost, GetNetEntity(effect), structure);
        var doAfter = new DoAfterArgs(EntityManager, user, delay, ev, user, used: sheets)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = sheets != null,
            BreakOnDropItem = sheets != null,
        };

        if (_doAfter.TryStartDoAfter(doAfter))
            return true;

        QueueDel(effect);
        return false;
    }

    private void OnBuildDoAfter(Entity<ReplicatorComponent> ent, ref ReplicatorBuildDoAfterEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        QueueDel(GetEntity(args.Effect));

        if (args.Cancelled
            || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true)
            || !CanPlace(ent, args.Prototype, GetCoordinates(args.Location), out var location))
            return;

        if (args.Structure is not { } structure)
        {
            if (_hive.TrySpend(hive, args.Cost, ent))
                SpawnAttachedTo(args.Prototype, location);

            return;
        }

        var cost = GetCost(ProtoMan.Index(structure));
        if (args.Used is not { } sheets || !_hands.IsHolding(ent.Owner, sheets) || !TryPay(hive, sheets, cost))
        {
            Fail(ent, Loc.GetString("replicator-build-fail-sheets", ("cost", cost)));
            return;
        }

        var built = SpawnAttachedTo(args.Prototype, location);
        EnsureComp<ReplicatorHiveStructureComponent>(built).Structure = structure;

        if (TryComp<ReplicatorBuilderComponent>(ent, out var builder) && builder.Selected == structure)
            builder.Selected = null;
    }

    /// <summary>
    /// The price of the next structure of this kind, in whole sheets.
    /// </summary>
    public int GetCost(ReplicatorStructurePrototype structure)
    {
        if (structure.CostGrowth == 1f)
            return structure.Cost;

        var standing = 0;
        var query = EntityQueryEnumerator<ReplicatorHiveStructureComponent>();
        while (query.MoveNext(out var built))
        {
            if (built.Structure == structure.ID)
                standing++;
        }

        return (int) MathF.Round(structure.Cost * MathF.Pow(structure.CostGrowth, standing));
    }

    /// <summary>
    /// What the held stack cannot cover comes out of the nest's stock.
    /// </summary>
    private int GetShortfall(EntityUid sheets, int cost)
    {
        return Math.Max(cost - _stack.GetCount(sheets), 0) * SharedReplicatorHiveSystem.UnitsPerSheet;
    }

    private bool TryPay(Entity<ReplicatorHiveComponent> hive, EntityUid sheets, int cost)
    {
        var held = Math.Min(_stack.GetCount(sheets), cost);
        return _hive.TrySpend(hive, GetShortfall(sheets, cost)) && _stack.TryUse(sheets, held);
    }

    private bool CanPlace(EntityUid user, EntProtoId prototype, EntityCoordinates target, out EntityCoordinates location)
    {
        location = default;

        if (!_conversion.TryGetFloor(target, out _, out var tile))
        {
            Fail(user, Loc.GetString("replicator-construction-fail-no-floor"));
            return false;
        }

        if (!_conversion.IsHiveFloor(user, tile))
        {
            Fail(user, Loc.GetString("replicator-construction-fail-not-hive-floor"));
            return false;
        }

        location = _turf.GetTileCenter(tile);
        if (IsOccupied(tile, location))
        {
            Fail(user, Loc.GetString("replicator-construction-fail-occupied"));
            return false;
        }

        var attempt = new ReplicatorBuildAttemptEvent(user, prototype, location);
        RaiseLocalEvent(ref attempt);

        if (attempt.FailReason is not { } reason)
            return true;

        Fail(user, reason);
        return false;
    }

    private bool IsOccupied(TileRef tile, EntityCoordinates center)
    {
        if (_turf.IsTileBlocked(tile, CollisionGroup.MobMask))
            return true;

        _mobs.Clear();
        _lookup.GetEntitiesInRange(center, MobSearchRange, _mobs);
        return _mobs.Count > 0;
    }

    /// <summary>
    /// Finds a free tile right next to a solid machine, so that what it makes does not end up stuck inside.
    /// </summary>
    /// <param name="machine">The machine.</param>
    /// <param name="footprintRadius">How many tiles the machine takes up on every side of its centre.</param>
    /// <param name="location">The centre of the free tile.</param>
    public bool TryGetHatch(EntityUid machine, int footprintRadius, out EntityCoordinates location)
    {
        location = default;

        var xform = Transform(machine);
        if (!TryComp<MapGridComponent>(xform.GridUid, out var gridComp))
            return false;

        var grid = new Entity<MapGridComponent>(xform.GridUid.Value, gridComp);
        var origin = _map.TileIndicesFor(grid, grid, xform.Coordinates);

        foreach (var direction in HatchDirections)
        {
            if (TryGetFreeTile(grid, origin + direction.ToIntVec() * (footprintRadius + 1), out location))
                return true;
        }

        for (var shift = 1; shift <= footprintRadius; shift++)
        {
            foreach (var direction in HatchDirections)
            {
                var reach = direction.ToIntVec() * (footprintRadius + 1);
                var side = new Vector2i(Math.Abs(direction.ToIntVec().Y), Math.Abs(direction.ToIntVec().X)) * shift;
                if (TryGetFreeTile(grid, origin + reach + side, out location) || TryGetFreeTile(grid, origin + reach - side, out location))
                    return true;
            }
        }

        return false;
    }

    private bool TryGetFreeTile(Entity<MapGridComponent> grid, Vector2i indices, out EntityCoordinates location)
    {
        location = default;
        if (!_map.TryGetTileRef(grid, grid, indices, out var tile)
            || _turf.IsSpace(tile)
            || _turf.IsTileBlocked(tile, CollisionGroup.SmallMobMask))
            return false;

        location = _turf.GetTileCenter(tile);
        return true;
    }

    private void Fail(EntityUid uid, string message)
    {
        _popup.PopupEntity(message, uid, uid, PopupType.SmallCaution);
    }
}

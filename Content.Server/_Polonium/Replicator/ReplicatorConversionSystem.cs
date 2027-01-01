using Content.Server.Destructible;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.DoAfter;
using Content.Shared.Maps;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Wall;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Turns station floors and walls into those of the hive.
/// </summary>
public sealed partial class ReplicatorConversionSystem : EntitySystem
{
    private static readonly ProtoId<TagPrototype> DiagonalTag = "Diagonal";

    private static readonly SoundSpecifier ConvertSound = new SoundPathSpecifier("/Audio/_Polonium/Effects/Replicators/convert.ogg",
        AudioParams.Default.WithVolume(-7f).WithVariation(0.1f));

    private static readonly Vector2i[] SpreadOffsets = [Vector2i.Right, Vector2i.Left, Vector2i.Up, Vector2i.Down];

    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitions = default!;
    [Dependency] private DestructibleSystem _destructible = default!;
    [Dependency] private ReplicatorHiveSystem _hive = default!;
    [Dependency] private ReplicatorModuleSystem _modules = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private TileSystem _tile = default!;
    [Dependency] private TurfSystem _turf = default!;

    private readonly List<EntityUid> _anchored = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorComponent, ReplicatorConvertFloorActionEvent>(OnConvertFloor);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorConvertFloorDoAfterEvent>(OnConvertFloorDoAfter);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorConvertWallActionEvent>(OnConvertWall);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorReinforceWallActionEvent>(OnReinforceWall);
        SubscribeLocalEvent<ReplicatorComponent, ReplicatorReplaceWallDoAfterEvent>(OnReplaceWallDoAfter);
    }

    private void OnConvertFloor(Entity<ReplicatorComponent> ent, ref ReplicatorConvertFloorActionEvent args)
    {
        if (args.Handled || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        if (!TryGetFloor(Transform(ent).Coordinates, out _, out var tile))
        {
            Fail(ent, "replicator-construction-fail-no-floor");
            return;
        }

        if (_turf.GetContentTileDefinition(tile).ID == args.Tile)
        {
            Fail(ent, "replicator-construction-fail-already-ours");
            return;
        }

        if (!_hive.CanAfford(hive, args.Cost, ent))
            return;

        var ev = new ReplicatorConvertFloorDoAfterEvent(GetNetCoordinates(_turf.GetTileCenter(tile)), args.Tile, args.Cost, args.Effect);
        args.Handled = TryStartDoAfter(ent, args.Delay * _modules.GetModifiers(ent.Owner).BuildTimeMultiplier, ev);
    }

    private void OnConvertFloorDoAfter(Entity<ReplicatorComponent> ent, ref ReplicatorConvertFloorDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        args.Handled = true;

        if (!_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        var floor = (ContentTileDefinition) _tileDefinitions[args.Tile];
        if (!TryGetFloor(GetCoordinates(args.Location), out var grid, out var tile)
            || tile.Tile.TypeId == floor.TileId
            || !_hive.TrySpend(hive, args.Cost, ent))
            return;

        _tile.ReplaceTile(tile, floor);
        PlayConvert(_turf.GetTileCenter(tile), args.Effect);

        if (!_modules.GetModifiers(ent.Owner).FloorSpread)
            return;

        foreach (var offset in SpreadOffsets)
        {
            if (!_map.TryGetTileRef(grid, grid, tile.GridIndices + offset, out var neighbour)
                || _turf.IsSpace(neighbour)
                || neighbour.Tile.TypeId == floor.TileId
                || !_hive.TrySpend(hive, args.Cost))
                continue;

            _tile.ReplaceTile(neighbour, floor);
            if (args.Effect is { } effect)
                SpawnAttachedTo(effect, _turf.GetTileCenter(neighbour));
        }
    }

    private void OnConvertWall(Entity<ReplicatorComponent> ent, ref ReplicatorConvertWallActionEvent args)
    {
        if (args.Handled || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        if (!TryGetFloor(args.Target, out var grid, out var tile) || FindWall(grid, tile.GridIndices) is not { } wall)
        {
            Fail(ent, "replicator-construction-fail-no-wall");
            return;
        }

        if (GetConvertBlocker(wall) is { } blocker)
        {
            Fail(ent, blocker);
            return;
        }

        if (!_hive.CanAfford(hive, args.Cost, ent))
            return;

        var ev = new ReplicatorReplaceWallDoAfterEvent(GetReplacement(wall, args.Conversion), args.Cost, args.Effect);
        args.Handled = TryStartDoAfter(ent, args.Delay * _modules.GetModifiers(ent.Owner).BuildTimeMultiplier, ev, wall);
    }

    private void OnReinforceWall(Entity<ReplicatorComponent> ent, ref ReplicatorReinforceWallActionEvent args)
    {
        if (args.Handled || !_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        if (!TryGetFloor(args.Target, out var grid, out var tile) || FindWall(grid, tile.GridIndices) is not { } wall)
        {
            Fail(ent, "replicator-construction-fail-no-wall");
            return;
        }

        if (!_tag.HasTag(wall, SharedReplicatorHiveSystem.StructureTag))
        {
            Fail(ent, "replicator-construction-fail-reinforce-foreign");
            return;
        }

        if (Prototype(wall)?.ID != args.Wall.Id)
        {
            Fail(ent, "replicator-construction-fail-reinforce-done");
            return;
        }

        if (!_hive.CanAfford(hive, args.Cost, ent))
            return;

        args.Handled = TryStartDoAfter(ent, args.Delay, new ReplicatorReplaceWallDoAfterEvent(args.ReinforcedWall, args.Cost, args.Effect), wall);
    }

    private void OnReplaceWallDoAfter(Entity<ReplicatorComponent> ent, ref ReplicatorReplaceWallDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } wall)
            return;

        args.Handled = true;

        if (!_hive.TryGetHive(ent.AsNullable(), out var hive, popup: true))
            return;

        // Another replicator could have replaced the wall this very tick.
        if (EntityManager.IsQueuedForDeletion(wall) || !Transform(wall).Anchored || !_hive.TrySpend(hive, args.Cost, ent))
            return;

        var location = Transform(wall).Coordinates;
        ReplaceWall(wall, args.Replacement, location);
        PlayConvert(location, args.Effect);
    }

    /// <summary>
    /// Turns the tile and the wall on it over to the hive at once.
    /// </summary>
    public void ConvertTile(Entity<MapGridComponent> grid, Vector2i indices, ReplicatorHiveConversion conversion)
    {
        if (!_map.TryGetTileRef(grid, grid, indices, out var tile) || _turf.IsSpace(tile))
            return;

        var location = _turf.GetTileCenter(tile);
        var converted = false;

        if (FindWall(grid, indices) is { } wall && GetConvertBlocker(wall) == null)
        {
            ReplaceWall(wall, GetReplacement(wall, conversion), location);
            converted = true;
        }

        var floor = (ContentTileDefinition) _tileDefinitions[conversion.Tile];
        if (tile.Tile.TypeId != floor.TileId)
        {
            _tile.ReplaceTile(tile, floor);
            converted = true;
        }

        if (!converted)
            return;

        if (conversion.ConvertEffect is { } effect && _random.Prob(conversion.ConvertEffectChance))
            SpawnAttachedTo(effect, location);

        if (_timing.CurTime < conversion.NextConvertSound)
            return;

        conversion.NextConvertSound = _timing.CurTime + conversion.ConvertSoundInterval;
        _audio.PlayPvs(conversion.ConvertSound, location);
    }

    /// <summary>
    /// Gets the floor at the coordinates. Space and bare lattice do not count as one.
    /// </summary>
    public bool TryGetFloor(EntityCoordinates coordinates, out Entity<MapGridComponent> grid, out TileRef tile)
    {
        grid = default;
        tile = default;

        if (!_turf.TryGetTileRef(coordinates, out var tileRef)
            || _turf.IsSpace(tileRef.Value)
            || !TryComp<MapGridComponent>(tileRef.Value.GridUid, out var gridComp))
            return false;

        grid = (tileRef.Value.GridUid, gridComp);
        tile = tileRef.Value;
        return true;
    }

    /// <summary>
    /// Whether the replicator can build on the tile.
    /// </summary>
    public bool IsHiveFloor(Entity<ReplicatorBuilderComponent?> builder, TileRef tile)
    {
        return Resolve(builder, ref builder.Comp, false) && _turf.GetContentTileDefinition(tile).ID == builder.Comp.Floor;
    }

    private bool TryStartDoAfter(EntityUid user, TimeSpan delay, DoAfterEvent ev, EntityUid? target = null)
    {
        return _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, user, delay, ev, user, target: target)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = false,
        });
    }

    private EntityUid? FindWall(Entity<MapGridComponent> grid, Vector2i indices)
    {
        _anchored.Clear();
        _map.GetAnchoredEntities(grid, indices, _anchored);

        foreach (var uid in _anchored)
        {
            if (HasComp<WallComponent>(uid))
                return uid;
        }

        return null;
    }

    private LocId? GetConvertBlocker(EntityUid wall)
    {
        if (_tag.HasTag(wall, SharedReplicatorHiveSystem.StructureTag))
            return "replicator-construction-fail-already-ours";

        if (_tag.HasTag(wall, DiagonalTag) || !HasComp<DestructibleComponent>(wall))
            return "replicator-construction-fail-wall";

        return null;
    }

    private EntProtoId GetReplacement(EntityUid wall, ReplicatorWallConversion conversion)
    {
        return _destructible.DestroyedAt(wall).Float() >= conversion.ReinforcedThreshold ? conversion.ReinforcedWall : conversion.Wall;
    }

    private void ReplaceWall(EntityUid wall, EntProtoId replacement, EntityCoordinates location)
    {
        QueueDel(wall);
        SpawnAttachedTo(replacement, location);
    }

    private void PlayConvert(EntityCoordinates location, EntProtoId? effect)
    {
        if (effect != null)
            SpawnAttachedTo(effect, location);

        _audio.PlayPvs(ConvertSound, location);
    }

    private void Fail(EntityUid uid, LocId message)
    {
        _popup.PopupEntity(Loc.GetString(message), uid, uid, PopupType.SmallCaution);
    }
}

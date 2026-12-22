using Content.Shared._Polonium.Forensics;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Content.Shared.Inventory;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Spawners;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Blood that was cleaned up leaves a trace no one can see until luminol or a UV lamp makes it glow.
/// </summary>
public sealed partial class LatentBloodSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private ForensicsSystem _forensics = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MapSystem _map = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private TransformSystem _transform = default!;

    private static readonly EntProtoId FloorGlow = "LatentBloodGlow";
    private static readonly EntProtoId ItemGlow = "LatentBloodGlowItem";

    private readonly HashSet<Entity<ForensicTracesComponent>> _found = [];

    /// <summary>
    /// When each puddle appeared. Not a component, it would have to be added to every puddle as it spawns.
    /// </summary>
    private readonly Dictionary<EntityUid, TimeSpan> _spilledAt = [];

    /// <summary>
    /// When the blood of each person was last spilled into a puddle, which may be much later than the puddle itself.
    /// </summary>
    private readonly Dictionary<EntityUid, Dictionary<string, TimeSpan>> _bledAt = [];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PuddleComponent, PuddleWashedEvent>(OnPuddleWashed);
        SubscribeLocalEvent<PuddleComponent, PuddleFilledEvent>(OnPuddleFilled);
        SubscribeLocalEvent<PuddleComponent, ComponentStartup>(OnPuddleStartup);
        SubscribeLocalEvent<PuddleComponent, ComponentShutdown>(OnPuddleShutdown);
    }

    private void OnPuddleStartup(Entity<PuddleComponent> ent, ref ComponentStartup args)
    {
        _spilledAt[ent] = _timing.CurTime;
    }

    private void OnPuddleShutdown(Entity<PuddleComponent> ent, ref ComponentShutdown args)
    {
        _spilledAt.Remove(ent);
        _bledAt.Remove(ent);
    }

    private void OnPuddleFilled(Entity<PuddleComponent> ent, ref PuddleFilledEvent args)
    {
        foreach (var dna in _forensics.GetSolutionsDNA(args.Added))
        {
            _bledAt.GetOrNew(ent)[dna] = _timing.CurTime;
        }
    }

    /// <summary>
    /// When someone's blood was last spilled into a puddle, or false if it is not a puddle.
    /// </summary>
    public bool TryGetSpillTime(EntityUid puddle, string dna, out TimeSpan time)
    {
        return _bledAt.TryGetValue(puddle, out var blood) && blood.TryGetValue(dna, out time)
               || _spilledAt.TryGetValue(puddle, out time);
    }

    /// <summary>
    /// Whose blood is in a puddle, and how much there is in it.
    /// </summary>
    public List<string> GetPuddleBlood(Entity<PuddleComponent?> puddle, out FixedPoint2 volume)
    {
        volume = FixedPoint2.Zero;
        if (!Resolve(puddle, ref puddle.Comp, false)
            || !_solutions.ResolveSolution(puddle.Owner, puddle.Comp.SolutionName, ref puddle.Comp.Solution, out var solution))
            return [];

        volume = solution.Volume;
        return _forensics.GetSolutionsDNA(solution);
    }

    private void OnPuddleWashed(Entity<PuddleComponent> ent, ref PuddleWashedEvent args)
    {
        var dnas = _forensics.GetSolutionsDNA(args.Removed);
        var xform = Transform(ent);
        if (dnas.Count == 0 || xform.GridUid is not { } grid || !TryComp<MapGridComponent>(grid, out var mapGrid))
            return;

        var tile = _map.TileIndicesFor(grid, mapGrid, xform.Coordinates);
        var stains = EnsureComp<LatentBloodGridComponent>(grid).Stains;
        if (!stains.TryGetValue(tile, out var stain))
            stains[tile] = stain = new LatentBloodStain();

        stain.Dnas.UnionWith(dnas);
    }

    /// <summary>
    /// The latent DNA on an entity, provided it is glowing right now.
    /// </summary>
    public IEnumerable<string> GetRevealedDna(EntityUid uid)
    {
        return TryComp<ForensicTracesComponent>(uid, out var traces) && Exists(traces.Glow) ? traces.LatentDnas : [];
    }

    /// <summary>
    /// Makes latent blood on a tile, on the things lying there and on the clothes of whoever stands there glow.
    /// </summary>
    public void RevealTile(TileRef tile, float seconds)
    {
        RevealStain(tile.GridUid, tile.GridIndices, seconds);

        foreach (var uid in _lookup.GetLocalEntitiesIntersecting(tile, 0f, LookupFlags.Uncontained))
        {
            RevealEntity(uid, seconds);
        }
    }

    /// <summary>
    /// Makes latent blood in a circle glow.
    /// </summary>
    public void RevealArea(EntityCoordinates center, float range, float seconds)
    {
        if (_transform.GetGrid(center) is { } grid
            && TryComp<LatentBloodGridComponent>(grid, out var latent)
            && TryComp<MapGridComponent>(grid, out var mapGrid))
        {
            foreach (var tile in _map.GetLocalTilesIntersecting(grid, mapGrid, new Circle(_transform.WithEntityId(center, grid).Position, range)))
            {
                if (latent.Stains.ContainsKey(tile.GridIndices))
                    RevealStain(grid, tile.GridIndices, seconds);
            }
        }

        _found.Clear();
        _lookup.GetEntitiesInRange(center, range, _found, LookupFlags.Uncontained);
        foreach (var ent in _found)
        {
            RevealItem(ent, seconds);
        }
    }

    private void RevealStain(EntityUid grid, Vector2i tile, float seconds)
    {
        if (!TryComp<LatentBloodGridComponent>(grid, out var latent) || !latent.Stains.TryGetValue(tile, out var stain))
            return;

        if (stain.Glow is not { } glow || !TryExtendGlow(glow, seconds))
        {
            glow = Spawn(FloorGlow, _map.GridTileToLocal(grid, Comp<MapGridComponent>(grid), tile));
            stain.Glow = glow;
            EnsureComp<TimedDespawnComponent>(glow).Lifetime = seconds;
        }

        // The scanner reads the glow like any other stain. More blood may have been washed off since it lit up.
        var forensics = EnsureComp<ForensicsComponent>(glow);
        if (forensics.DNAs.IsSupersetOf(stain.Dnas))
            return;

        forensics.DNAs.UnionWith(stain.Dnas);
        forensics.CanDnaBeCleaned = false;
        Dirty(glow, forensics);
    }

    private void RevealEntity(EntityUid uid, float seconds)
    {
        if (TryComp<ForensicTracesComponent>(uid, out var traces))
            RevealItem((uid, traces), seconds);

        if (!TryComp<InventoryComponent>(uid, out var inventory))
            return;

        var slots = _inventory.GetSlotEnumerator((uid, inventory), SlotFlags.WITHOUT_POCKET);
        while (slots.NextItem(out var item))
        {
            if (TryComp(item, out traces))
                RevealItem((item, traces), seconds);
        }
    }

    private void RevealItem(Entity<ForensicTracesComponent> ent, float seconds)
    {
        if (ent.Comp.LatentDnas.Count == 0 || TryExtendGlow(ent.Comp.Glow, seconds))
            return;

        var glow = SpawnAttachedTo(ItemGlow, new EntityCoordinates(ent, default));
        ent.Comp.Glow = glow;
        EnsureComp<TimedDespawnComponent>(glow).Lifetime = seconds;
    }

    /// <summary>
    /// Keeps a glow that is already there, without cutting a longer one short.
    /// </summary>
    private bool TryExtendGlow(EntityUid? glow, float seconds)
    {
        if (!TryComp<TimedDespawnComponent>(glow, out var despawn))
            return false;

        despawn.Lifetime = Math.Max(despawn.Lifetime, seconds);
        return true;
    }

    /// <summary>
    /// Destroys latent blood on a tile and on the things lying there for good.
    /// </summary>
    public void EraseTile(TileRef tile)
    {
        if (TryComp<LatentBloodGridComponent>(tile.GridUid, out var latent)
            && latent.Stains.Remove(tile.GridIndices, out var stain))
            QueueDel(stain.Glow);

        foreach (var uid in _lookup.GetLocalEntitiesIntersecting(tile, 0f, LookupFlags.Uncontained))
        {
            if (!TryComp<ForensicTracesComponent>(uid, out var traces))
                continue;

            traces.LatentDnas.Clear();
            QueueDel(traces.Glow);
        }
    }
}

using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Server.NodeContainer;
using Content.Server.Power.EntitySystems;
using Content.Server.Power.NodeGroups;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Atmos.Components;
using Content.Shared.Electrocution;
using Content.Shared.Maps;
using Content.Shared.Mobs.Components;
using Content.Shared.NodeContainer;
using Robust.Server.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Voidwalker;

public sealed partial class VoidGlassSystem : SharedVoidGlassSystem
{
    [Dependency] private AirtightSystem _airtight = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;

    /// <summary>
    /// How often soft glass checks if somebody still stands in it.
    /// </summary>
    private static readonly TimeSpan OccupiedDelay = TimeSpan.FromSeconds(0.5);

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ShatteredGlassComponent, ComponentShutdown>(OnShatteredShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var soft = EntityQueryEnumerator<SoftGlassComponent>();
        while (soft.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.Until)
                continue;

            if (IsOccupied(uid))
                comp.Until = _timing.CurTime + OccupiedDelay;
            else
                RemCompDeferred<SoftGlassComponent>(uid);
        }

        var shattered = EntityQueryEnumerator<ShatteredGlassComponent>();
        while (shattered.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.Until)
                continue;

            if (IsOccupied(uid))
                comp.Until = _timing.CurTime + OccupiedDelay;
            else
                RemCompDeferred<ShatteredGlassComponent>(uid);
        }
    }

    /// <summary>
    /// Lets everyone through this window or grille for a while. The air stays where it is.
    /// </summary>
    public void Soften(EntityUid uid, TimeSpan time)
    {
        var until = _timing.CurTime + time;
        var soft = EnsureComp<SoftGlassComponent>(uid);
        if (soft.Until < until)
            soft.Until = until;
    }

    /// <summary>
    /// Softens all the glass on a tile, except for a grille with power in it.
    /// </summary>
    public void SoftenTile(Entity<MapGridComponent> grid, Vector2i tile, TimeSpan time)
    {
        var anchored = _map.GetAnchoredEntities(grid, grid.Comp, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (IsGlass(uid.Value) && !IsLive(uid.Value))
                Soften(uid.Value, time);
        }
    }

    /// <summary>
    /// Breaks this window or grille for a while: people and air go through until it grows back.
    /// </summary>
    public bool TryShatter(EntityUid uid, TimeSpan time)
    {
        if (!IsGlass(uid) || IsOverLiveGrille(uid) || TerminatingOrDeleted(uid))
            return false;

        if (TryComp<ShatteredGlassComponent>(uid, out var broken))
        {
            broken.Until = _timing.CurTime + time;
            return true;
        }

        var shattered = AddComp<ShatteredGlassComponent>(uid);
        shattered.Until = _timing.CurTime + time;
        _physics.SetCanCollide(uid, false);

        if (TryComp<AirtightComponent>(uid, out var airtight) && airtight.AirBlocked)
        {
            shattered.WasAirtight = true;
            _airtight.SetAirblocked((uid, airtight), false);
        }

        return true;
    }

    private void OnShatteredShutdown(Entity<ShatteredGlassComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        _physics.SetCanCollide(ent, true);
        if (ent.Comp.WasAirtight && TryComp<AirtightComponent>(ent, out var airtight))
            _airtight.SetAirblocked((ent, airtight), true);
    }

    /// <summary>
    /// A grille that would shock whoever touches it. Unlike for people, a window on top of it does not help.
    /// </summary>
    public override bool IsLive(EntityUid uid)
    {
        if (!TryComp<ElectrifiedComponent>(uid, out var electrified) || !electrified.Enabled)
            return false;

        if (electrified.UsesApcPower)
            return this.IsPowered(uid, EntityManager);

        if (!electrified.RequirePower)
            return true;

        return TryComp<NodeContainerComponent>(uid, out var nodes)
            && (HasPower(nodes, electrified.HighVoltageNode)
                || HasPower(nodes, electrified.MediumVoltageNode)
                || HasPower(nodes, electrified.LowVoltageNode));
    }

    /// <summary>
    /// This grille has power in it, or the grille under this window has.
    /// </summary>
    public bool IsOverLiveGrille(EntityUid uid)
    {
        if (IsLive(uid))
            return true;

        var xform = Transform(uid);
        if (!xform.Anchored || !TryComp<MapGridComponent>(xform.GridUid, out var grid))
            return false;

        var tile = _map.TileIndicesFor(xform.GridUid.Value, grid, xform.Coordinates);
        var anchored = _map.GetAnchoredEntities(xform.GridUid.Value, grid, tile);
        while (anchored.MoveNext(out var other))
        {
            if (IsGlass(other.Value) && IsLive(other.Value))
                return true;
        }

        return false;
    }

    private static bool HasPower(NodeContainerComponent nodes, string? id)
    {
        return id != null
            && nodes.Nodes.TryGetValue(id, out var node)
            && node.NodeGroup is IBasePowerNet { NetworkNode.LastCombinedMaxSupply: > 0 };
    }

    private bool IsOccupied(EntityUid uid)
    {
        _mobs.Clear();
        _lookup.GetEntitiesIntersecting(Transform(uid).MapID, _lookup.GetWorldAABB(uid).Enlarged(-0.05f), _mobs, LookupFlags.Dynamic | LookupFlags.Sundries);
        return _mobs.Count > 0;
    }
}

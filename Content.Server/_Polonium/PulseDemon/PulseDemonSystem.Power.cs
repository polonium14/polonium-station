using Content.Server.Power.Components;
using Content.Server.Power.NodeGroups;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.APC;
using Content.Shared.NodeContainer;
using Content.Shared.Physics;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// Where the demon is in the power network and what it takes from it.
/// It only ever looks at its own tile, and it is an ordinary load on the network of the cable it is in.
/// </summary>
public sealed partial class PulseDemonSystem
{
    [Dependency] private SharedBatterySystem _battery = default!;

    [Dependency] private EntityQuery<ApcComponent> _apcQuery = default!;
    [Dependency] private EntityQuery<BatteryComponent> _batteryQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<NodeContainerComponent> _nodeQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;
    [Dependency] private EntityQuery<PowerConsumerComponent> _consumerQuery = default!;
    [Dependency] private EntityQuery<PowerNetworkBatteryComponent> _netBatteryQuery = default!;

    private void Scan(Entity<PulseDemonComponent> ent, TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
        {
            ent.Comp.LastGrid = null;
            LeaveCable(ent);
            SetMachine(ent, null);
            UpdateCover(ent, false);
            return;
        }

        var tile = Map.LocalToTile(gridUid, grid, xform.Coordinates);
        if (gridUid == ent.Comp.LastGrid
            && tile == ent.Comp.LastTile
            && ent.Comp.NextScan > _timing.CurTime
            && !(ent.Comp.Machine is { } known && TerminatingOrDeleted(known)))
            return;

        ent.Comp.NextScan = _timing.CurTime + ent.Comp.ScanInterval;

        _consumerQuery.TryComp(ent, out var consumer);
        var needed = consumer?.DrawRate ?? 0f;

        EntityUid? cable = null;
        IBasePowerNet? net = null;
        EntityUid? machine = null;
        var inWall = false;
        var anchored = Map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (anchored.MoveNext(out var uid))
        {
            if (CableQuery.HasComp(uid))
            {
                // The one that has power is better than the others.
                if (GetNet(uid.Value) is { } found && (net == null || !HasSupply(net, needed) && HasSupply(found, needed)))
                {
                    cable = uid;
                    net = found;
                }
            }
            else if (_apcQuery.HasComp(uid) || _netBatteryQuery.HasComp(uid) && _batteryQuery.HasComp(uid))
            {
                machine = uid;
            }
            else if (_physicsQuery.TryComp(uid, out var body) && body.CanCollide && (body.CollisionLayer & (int) CollisionGroup.Impassable) != 0)
            {
                inWall = true;
            }
        }

        ent.Comp.Cable = cable;
        if (consumer != null && !ReferenceEquals(consumer.Net, net))
            consumer.Net = net;

        SetMachine(ent, machine);
        UpdateCover(ent, machine != null || cable != null && (inWall || _subFloor.HasFloorCover(gridUid, grid, tile)));

        ent.Comp.LastGrid = gridUid;
        ent.Comp.LastTile = tile;

        // Only when it stops, otherwise it would start on every APC it runs through.
        if (machine is { } apc && _apcQuery.HasComp(apc) && _physicsQuery.TryComp(ent, out var own) && own.LinearVelocity.LengthSquared() < 0.01f)
            TryHijack(ent, apc);
    }

    private IBasePowerNet? GetNet(EntityUid cable)
    {
        if (!_nodeQuery.TryComp(cable, out var nodes))
            return null;

        foreach (var node in nodes.Nodes.Values)
        {
            if (node.NodeGroup is IBasePowerNet net)
                return net;
        }

        return null;
    }

    /// <summary>
    /// Whether a network carries at least this many watts. What the demon itself gets doesn't say much about that,
    /// because charging SMES units share out everything a generator gives, and then nobody gets as much as they want.
    /// </summary>
    public static bool HasSupply(IBasePowerNet net, float watts)
    {
        return net.NetworkNode.LastCombinedSupply >= watts;
    }

    private void LeaveCable(Entity<PulseDemonComponent> ent)
    {
        ent.Comp.Cable = null;
        if (_consumerQuery.TryComp(ent, out var consumer) && consumer.Net != null)
            consumer.ClearNet();
    }

    private void SetMachine(Entity<PulseDemonComponent> ent, EntityUid? machine)
    {
        if (ent.Comp.Machine == machine)
            return;

        if (ent.Comp.InHijackedApc)
            LoseControl(ent);

        ent.Comp.Machine = machine;
        ent.Comp.InHijackedApc = machine is { } apc && ent.Comp.HijackedApcs.Contains(apc);
        Dirty(ent);
    }

    /// <summary>
    /// Whether there is anything to live on here.
    /// </summary>
    private bool HasPower(Entity<PulseDemonComponent> ent)
    {
        if (ent.Comp.Machine is { } machine && _battery.GetCharge((machine, null)) >= 1f)
            return true;

        return ent.Comp.Cable != null
            && _consumerQuery.TryComp(ent, out var consumer)
            && consumer.Net is { } net
            && HasSupply(net, consumer.DrawRate);
    }

    /// <summary>
    /// Moves energy from the battery of a machine to the demon.
    /// </summary>
    /// <returns>Joules it got.</returns>
    private float Drain(Entity<PulseDemonComponent> ent, EntityUid source, float cycles = 1f)
    {
        if (!_batteryQuery.TryComp(source, out var battery))
            return 0f;

        var amount = ent.Comp.DrainPerCycle * cycles;
        if (!_apcQuery.HasComp(source))
            amount *= ent.Comp.StorageDrainMultiplier;

        amount = Math.Min(amount, _battery.GetCharge((source, battery)));
        amount = Math.Min(amount, GetMaxCharge(ent) - ent.Comp.Charge);
        if (amount <= 0f)
            return 0f;

        _battery.UseCharge((source, battery), amount);
        ChangeCharge(ent, amount);
        if (GetRole(ent) is { } role)
            role.Comp.Drained += amount;

        return amount;
    }

    public float GetMaxCharge(Entity<PulseDemonComponent> ent)
    {
        return ent.Comp.BaseMaxCharge + ent.Comp.MaxChargePerApc * ent.Comp.HijackedApcs.Count;
    }

    private void ChangeCharge(Entity<PulseDemonComponent> ent, float amount)
    {
        var charge = Math.Clamp(ent.Comp.Charge + amount, 0f, GetMaxCharge(ent));
        if (MathHelper.CloseTo(charge, ent.Comp.Charge))
            return;

        ent.Comp.Charge = charge;
        Dirty(ent);
        UpdateLight(ent);
    }
}

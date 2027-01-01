using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Materials;
using Content.Shared.Popups;
using Content.Shared.Stacks;

namespace Content.Server._Polonium.Replicator;

public sealed partial class ReplicatorHiveSystem
{
    /// <summary>
    /// Gets the nest the replicator belongs to.
    /// </summary>
    /// <param name="popup">Whether the replicator is told when it has no nest.</param>
    public bool TryGetHive(Entity<ReplicatorComponent?> replicator,
        out Entity<ReplicatorHiveComponent, ReplicatorNestComponent> hive,
        bool popup = false)
    {
        hive = default;

        if (Resolve(replicator, ref replicator.Comp, false)
            && replicator.Comp.MyNest is { } uid
            && !TerminatingOrDeleted(uid)
            && TryComp<ReplicatorHiveComponent>(uid, out var hiveComp)
            && TryComp<ReplicatorNestComponent>(uid, out var nest))
        {
            hive = (uid, hiveComp, nest);
            return true;
        }

        if (popup)
            _popup.PopupEntity(Loc.GetString("replicator-construction-fail-no-nest"), replicator, replicator, PopupType.SmallCaution);

        return false;
    }

    /// <summary>
    /// Makes the replicator a member of the nest's hive.
    /// </summary>
    public void JoinHive(Entity<ReplicatorComponent?> replicator, Entity<ReplicatorNestComponent?> nest)
    {
        if (!Resolve(replicator, ref replicator.Comp, false) || !Resolve(nest, ref nest.Comp, false))
            return;

        replicator.Comp.MyNest = nest;
        nest.Comp.SpawnedMinions.Add(replicator);
    }

    /// <summary>
    /// Shows the message to every living member of the hive.
    /// </summary>
    public void NotifyHive(ReplicatorNestComponent nest, string message)
    {
        foreach (var minion in nest.SpawnedMinions)
        {
            if (!TerminatingOrDeleted(minion) && _mobState.IsAlive(minion))
                _popup.PopupEntity(message, minion, minion, PopupType.Medium);
        }
    }

    public int GetBudget(Entity<ReplicatorHiveComponent> hive)
    {
        return _materialStorage.GetMaterialAmount(hive, hive.Comp.Material);
    }

    /// <param name="user">The replicator that is told the price when the hive cannot pay it.</param>
    public bool CanAfford(Entity<ReplicatorHiveComponent> hive, int cost, EntityUid? user = null)
    {
        if (cost <= 0 || GetBudget(hive) >= cost)
            return true;

        if (user != null)
        {
            _popup.PopupEntity(Loc.GetString("replicator-construction-fail-budget", ("cost", ToSheets(cost))),
                user.Value, user.Value, PopupType.SmallCaution);
        }

        return false;
    }

    /// <param name="user">The replicator that is told the price when the hive cannot pay it.</param>
    public bool TrySpend(Entity<ReplicatorHiveComponent> hive, int cost, EntityUid? user = null)
    {
        return CanAfford(hive, cost, user)
            && (cost <= 0 || _materialStorage.TryChangeMaterialAmount(hive, hive.Comp.Material, -cost));
    }

    public void AddBudget(Entity<ReplicatorHiveComponent> hive, int amount)
    {
        if (amount > 0)
            _materialStorage.TryChangeMaterialAmount(hive, hive.Comp.Material, amount);
    }

    public void AddPoints(Entity<ReplicatorHiveComponent> hive, int points)
    {
        AddBudget(hive, points * hive.Comp.UnitsPerPoint);
    }

    /// <summary>
    /// How much of the hive's material the entity is made of.
    /// </summary>
    public int GetStoredBudget(Entity<ReplicatorHiveComponent> hive, EntityUid uid)
    {
        if (!TryComp<PhysicalCompositionComponent>(uid, out var composition)
            || !composition.MaterialComposition.TryGetValue(hive.Comp.Material, out var perItem))
            return 0;

        return TryComp<StackComponent>(uid, out var stack) ? perItem * stack.Count : perItem;
    }
}

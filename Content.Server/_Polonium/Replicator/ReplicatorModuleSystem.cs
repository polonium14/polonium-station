using Content.Server.Destructible;
using Content.Shared._Impstation.Replicator;
using Content.Shared._Polonium.Replicator;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Actions;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Replicator;

/// <summary>
/// Gives replicators their class and grows the stages of their modules.
/// </summary>
public sealed partial class ReplicatorModuleSystem : SharedReplicatorModuleSystem
{
    private static readonly ProtoId<DamageTypePrototype> HullDamageType = "Blunt";

    [Dependency] private MobThresholdSystem _mobThreshold = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorModulesComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<ReplicatorModulesComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<MobThresholdsComponent>(ent, out var thresholds)
            && _mobThreshold.TryGetThresholdForState(ent, MobState.Dead, out var deadAt, thresholds))
            UpdateDestruction(ent, deadAt.Value);
    }

    /// <summary>
    /// Rebuilds the replicator for the class, without checking whether it can take it or afford it.
    /// </summary>
    public void Specialize(Entity<ReplicatorModulesComponent> ent, ReplicatorClassPrototype prototype)
    {
        ent.Comp.Class = prototype.ID;
        Dirty(ent);

        EntityManager.AddComponents(ent, prototype.Components);

        UpdateModifiers(ent);
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
        UpdateHealth(ent);
    }

    /// <summary>
    /// Grows the next stage of the module, without checking whether the replicator can take it or afford it.
    /// </summary>
    public void Grow(Entity<ReplicatorModulesComponent> ent, ReplicatorModulePrototype module)
    {
        var number = GetStage(ent.AsNullable(), module.ID) + 1;
        if (number > module.Stages.Count)
            return;

        var stage = module.Stages[number - 1];
        ent.Comp.Stages[module.ID] = number;
        Dirty(ent);

        EntityManager.AddComponents(ent, stage.Components);
        AddItems(ent, stage, $"module-{module.ID}-{number}");
        AddSheetHands(ent, stage.SheetHands, $"{module.ID}-{number}");

        foreach (var action in stage.Actions)
        {
            _actions.AddAction(ent, action);
        }

        UpdateModifiers(ent);
        UpdateStunRay(ent);
        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
        _movementSpeed.RefreshWeightlessModifiers(ent.Owner);
        UpdateHealth(ent);
    }

    private void AddItems(EntityUid uid, ReplicatorModuleStage stage, string handPrefix)
    {
        for (var i = 0; i < stage.Items.Count; i++)
        {
            var hand = $"{handPrefix}-{i}";
            _hands.AddHand(uid, hand, HandLocation.Middle);
            _hands.TryPickup(uid, SpawnAttachedTo(stage.Items[i], Transform(uid).Coordinates), hand, checkActionBlocker: false, animate: false);
        }
    }

    private void AddSheetHands(EntityUid uid, int count, string handSuffix)
    {
        if (count <= 0
            || !TryComp<ReplicatorSheetHandComponent>(uid, out var sheetHand)
            || !_hands.TryGetHand(uid, sheetHand.HandId, out var template))
            return;

        for (var i = 0; i < count; i++)
        {
            var hand = $"{sheetHand.HandId}-{handSuffix}-{i}";
            _hands.AddHand(uid, hand, template.Value);
            sheetHand.ExtraHands.Add(hand);
        }
    }

    private void UpdateStunRay(Entity<ReplicatorModulesComponent> ent)
    {
        if (!TryComp<ReplicatorComponent>(ent, out var replicator)
            || !_hands.TryGetHeldItem(ent.Owner, replicator.StunRayHandId, out var gun))
            return;

        var boost = EnsureComp<ReplicatorGunBoostComponent>(gun.Value);
        boost.FireRateMultiplier = ent.Comp.Modifiers.FireRateMultiplier;
        Dirty(gun.Value, boost);

        _gun.RefreshModifiers(gun.Value);
        UpdateAmmo((gun.Value, boost), ent.Comp.Modifiers);
    }

    private void UpdateAmmo(Entity<ReplicatorGunBoostComponent> gun, ReplicatorModuleModifiers modifiers)
    {
        if (TryComp<BasicEntityAmmoProviderComponent>(gun, out var ammo) && ammo.Capacity is { } capacity)
        {
            gun.Comp.BaseCapacity ??= capacity;

            var boosted = gun.Comp.BaseCapacity.Value + modifiers.GunCapacityBonus;
            if (boosted != capacity)
            {
                ammo.Capacity = boosted;
                _gun.UpdateBasicEntityAmmoCount((gun.Owner, ammo), boosted);
            }
        }

        if (!TryComp<RechargeBasicEntityAmmoComponent>(gun, out var recharge))
            return;

        gun.Comp.BaseRechargeCooldown ??= recharge.RechargeCooldown;
        recharge.RechargeCooldown = gun.Comp.BaseRechargeCooldown.Value * modifiers.GunRechargeMultiplier;
        Dirty(gun.Owner, recharge);
    }

    private void UpdateHealth(Entity<ReplicatorModulesComponent> ent)
    {
        if (!TryGetForm(ent.AsNullable(), out _, out var form) || form.Health is not { } health)
            return;

        _mobThreshold.SetMobStateThreshold(ent, health, MobState.Dead);
        UpdateDestruction(ent, health);
    }

    private void UpdateDestruction(Entity<ReplicatorModulesComponent> ent, FixedPoint2 health)
    {
        if (!TryComp<DestructibleComponent>(ent, out var destructible))
            return;

        foreach (var threshold in destructible.Thresholds)
        {
            switch (threshold.Trigger)
            {
                case DamageTypeTrigger trigger when trigger.DamageType == HullDamageType:
                    trigger.Damage = health * ent.Comp.HullBreakMultiplier;
                    break;
                case DamageTrigger trigger:
                    trigger.Damage = health * ent.Comp.OverkillMultiplier;
                    break;
            }
        }
    }
}

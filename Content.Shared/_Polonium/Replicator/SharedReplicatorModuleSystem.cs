using System.Diagnostics.CodeAnalysis;
using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Prying.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Replicator;

/// <summary>
/// Applies what a replicator has gained from its class and grown modules.
/// </summary>
public abstract partial class SharedReplicatorModuleSystem : EntitySystem
{
    private static readonly ReplicatorModuleModifiers NoModifiers = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ReplicatorModulesComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<ReplicatorModulesComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<ReplicatorModulesComponent, GetPryTimeModifierEvent>(OnGetPryTime);
        SubscribeLocalEvent<ReplicatorModulesComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<ReplicatorModulesComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<ReplicatorGunBoostComponent, GunRefreshModifiersEvent>(OnRefreshGun);

        InitializeAbilities();
    }

    protected virtual void OnStartup(Entity<ReplicatorModulesComponent> ent, ref ComponentStartup args)
    {
        UpdateModifiers(ent);
    }

    private void OnRefreshSpeed(Entity<ReplicatorModulesComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.Modifiers.SpeedMultiplier, ent.Comp.Modifiers.SpeedMultiplier);
    }

    private void OnGetPryTime(Entity<ReplicatorModulesComponent> ent, ref GetPryTimeModifierEvent args)
    {
        args.PryTimeModifier *= MathF.Pow(ent.Comp.PryTimePerStage, GetTotalStages(ent.Comp));
    }

    private void OnDamageModify(Entity<ReplicatorModulesComponent> ent, ref DamageModifyEvent args)
    {
        if (ent.Comp.Modifiers.DamageCoefficient != 1f)
            args.Damage = ScaleHarm(args.Damage, ent.Comp.Modifiers.DamageCoefficient);
    }

    private void OnGetMeleeDamage(Entity<ReplicatorModulesComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.Weapon == ent.Owner)
            args.Damage += ent.Comp.Modifiers.MeleeBonus;
    }

    private void OnRefreshGun(Entity<ReplicatorGunBoostComponent> ent, ref GunRefreshModifiersEvent args)
    {
        args.FireRate *= ent.Comp.FireRateMultiplier;
    }

    protected void UpdateModifiers(Entity<ReplicatorModulesComponent> ent)
    {
        var total = new ReplicatorModuleModifiers();

        if (TryGetClass(ent.AsNullable(), out var prototype))
            total.SpeedMultiplier = prototype.SpeedMultiplier;

        foreach (var (id, stage) in ent.Comp.Stages)
        {
            if (stage <= 0 || !ProtoMan.TryIndex(id, out var module) || stage > module.Stages.Count)
                continue;

            var modifiers = module.Stages[stage - 1].Modifiers;
            total.SpeedMultiplier *= modifiers.SpeedMultiplier;
            total.FireRateMultiplier *= modifiers.FireRateMultiplier;
            total.GunCapacityBonus += modifiers.GunCapacityBonus;
            total.GunRechargeMultiplier *= modifiers.GunRechargeMultiplier;
            total.DamageCoefficient *= modifiers.DamageCoefficient;
            total.BuildTimeMultiplier *= modifiers.BuildTimeMultiplier;
            total.MeleeBonus += modifiers.MeleeBonus;
            total.TeleportDelayMultiplier *= modifiers.TeleportDelayMultiplier;
            total.TeleportParalyzeBonus += modifiers.TeleportParalyzeBonus;
            total.TeleportImmunityMultiplier *= modifiers.TeleportImmunityMultiplier;
            total.TowFrictionMultiplier *= modifiers.TowFrictionMultiplier;
            total.TowAccelerationMultiplier *= modifiers.TowAccelerationMultiplier;
            total.FloorSpread |= modifiers.FloorSpread;
        }

        ent.Comp.Modifiers = total;
    }

    /// <summary>
    /// The modifiers of the replicator's class and modules put together. Neutral for anything without modules.
    /// </summary>
    public ReplicatorModuleModifiers GetModifiers(Entity<ReplicatorModulesComponent?> ent)
    {
        return Resolve(ent, ref ent.Comp, false) ? ent.Comp.Modifiers : NoModifiers;
    }

    public bool TryGetClass(Entity<ReplicatorModulesComponent?> ent, [NotNullWhen(true)] out ReplicatorClassPrototype? prototype)
    {
        prototype = null;
        return Resolve(ent, ref ent.Comp, false) && ProtoMan.TryIndex(ent.Comp.Class, out prototype);
    }

    /// <summary>
    /// Gets the body the replicator has grown into, which depends on its class and the number of grown stages.
    /// </summary>
    public bool TryGetForm(Entity<ReplicatorModulesComponent?> ent,
        [NotNullWhen(true)] out ReplicatorClassPrototype? prototype,
        [NotNullWhen(true)] out ReplicatorClassForm? form)
    {
        form = null;
        if (!Resolve(ent, ref ent.Comp, false) || !TryGetClass(ent, out prototype))
        {
            prototype = null;
            return false;
        }

        var stages = GetTotalStages(ent.Comp);
        foreach (var candidate in prototype.Forms)
        {
            if (form == null || stages >= candidate.Stages)
                form = candidate;
        }

        return form != null;
    }

    public int GetStage(Entity<ReplicatorModulesComponent?> ent, ProtoId<ReplicatorModulePrototype> module)
    {
        return Resolve(ent, ref ent.Comp, false) ? ent.Comp.Stages.GetValueOrDefault(module) : 0;
    }

    public int GetTotalStages(ReplicatorModulesComponent modules)
    {
        var total = 0;
        foreach (var stage in modules.Stages.Values)
        {
            total += stage;
        }

        return total;
    }

    /// <summary>
    /// Why the replicator cannot take the class, or null when it can. A nest level of zero means it has no nest.
    /// </summary>
    public string? GetClassBlocker(Entity<ReplicatorModulesComponent> ent, ReplicatorClassPrototype prototype, int budget, int nestLevel)
    {
        return ent.Comp.Class != null
            ? Loc.GetString("replicator-class-fail-chosen")
            : GetHiveBlocker(prototype.Cost, 1, budget, nestLevel);
    }

    /// <summary>
    /// Why the replicator cannot grow the next stage of the module, or null when it can.
    /// A nest level of zero means it has no nest.
    /// </summary>
    public string? GetGrowBlocker(Entity<ReplicatorModulesComponent> ent, ReplicatorModulePrototype module, int budget, int nestLevel)
    {
        if (!TryGetClass(ent.AsNullable(), out var prototype) || !prototype.Modules.Contains(module.ID))
            return Loc.GetString("replicator-module-fail-class");

        var current = GetStage(ent.AsNullable(), module.ID);
        if (current >= module.Stages.Count)
            return Loc.GetString("replicator-module-fail-complete");

        if (GetTotalStages(ent.Comp) >= ent.Comp.MaxStages)
            return Loc.GetString("replicator-module-fail-full", ("limit", ent.Comp.MaxStages));

        var next = module.Stages[current];
        return GetHiveBlocker(next.Cost, next.MinNestLevel, budget, nestLevel);
    }

    private string? GetHiveBlocker(int cost, int minNestLevel, int budget, int nestLevel)
    {
        if (nestLevel < 1)
            return Loc.GetString("replicator-construction-fail-no-nest");

        if (nestLevel < minNestLevel)
            return Loc.GetString("replicator-build-fail-level", ("level", minNestLevel));

        if (budget < cost)
            return Loc.GetString("replicator-construction-fail-budget", ("cost", SharedReplicatorHiveSystem.ToSheets(cost)));

        return null;
    }

    /// <summary>
    /// Scales the harmful part of the damage and leaves any healing in it untouched.
    /// </summary>
    public static DamageSpecifier ScaleHarm(DamageSpecifier damage, float coefficient)
    {
        var scaled = new DamageSpecifier(damage);
        foreach (var (type, value) in damage.DamageDict)
        {
            if (value > 0)
                scaled.DamageDict[type] = value * coefficient;
        }

        return scaled;
    }
}

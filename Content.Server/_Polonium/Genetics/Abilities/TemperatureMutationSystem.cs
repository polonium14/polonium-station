// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Body.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Atmos;
using Content.Shared.Changeling;
using Content.Shared.Cloning.Events;
using Content.Shared.Temperature.Components;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class TemperatureMutationSystem : EntitySystem
{
    [Dependency] private EntityQuery<TemperatureDamageComponent> _damageQuery = default!;
    [Dependency] private EntityQuery<MutationComponent> _query = default!;
    [Dependency] private ThermalRegulatorSystem _regulator = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<TemperatureMutationComponent> ent, ref MutationAddedEvent args)
    {
        ChangeThresholds(args.Target, ent.Comp.ColdOffset, ent.Comp.HeatOffset);
        _regulator.ScaleRegulation(args.Target.Owner, ent.Comp.Shivering, ent.Comp.Sweating, ent.Comp.Metabolism, ent.Comp.Regulation);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<TemperatureMutationComponent> ent, ref MutationRemovedEvent args)
    {
        ChangeThresholds(args.Target, -ent.Comp.ColdOffset, -ent.Comp.HeatOffset);
        _regulator.ScaleRegulation(args.Target.Owner, 1f / ent.Comp.Shivering, 1f / ent.Comp.Sweating, 1f / ent.Comp.Metabolism, 1f / ent.Comp.Regulation);
    }

    [SubscribeLocalEvent]
    private void OnGetFireProtection(Entity<TemperatureMutationComponent> ent, ref GetFireProtectionEvent args)
    {
        args.Reduce(ent.Comp.FireProtection);
    }

    /// <summary>
    /// Cloning copies the changed thresholds, but the clone doesn't have the mutation so it could never get rid of them.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<TemperatureMutationComponent> ent, ref CloningEvent args)
    {
        if (args.Settings.Components.Contains(Factory.GetComponentName<TemperatureDamageComponent>()))
            ChangeThresholds(args.CloneUid, -ent.Comp.ColdOffset, -ent.Comp.HeatOffset);
    }

    /// <summary>
    /// The transformation replaced the thresholds of the changeling, but it still has the mutation.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnTransform(Entity<TemperatureMutationComponent> ent, ref AfterChangelingTransformEvent args)
    {
        if (_query.CompOrNull(ent)?.Target is { } target)
            ChangeThresholds(target, ent.Comp.ColdOffset, ent.Comp.HeatOffset);
    }

    private void ChangeThresholds(EntityUid uid, float cold, float heat)
    {
        if (!_damageQuery.TryComp(uid, out var damage))
            return;

        damage.ColdDamageThreshold += cold;
        damage.HeatDamageThreshold += heat;
    }
}

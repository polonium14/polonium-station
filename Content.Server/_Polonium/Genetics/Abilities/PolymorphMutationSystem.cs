// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Humanoid.Components;
using Content.Server.Polymorph.Components;
using Content.Server.Polymorph.Systems;
using Content.Shared.Humanoid;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class PolymorphMutationSystem : EntitySystem
{
    [Dependency] private PolymorphSystem _polymorph = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<PolymorphMutationComponent> ent, ref MutationAddedEvent args)
    {
        // the polymorph moves mutations to the new body automatically, it shouldn't polymorph again
        if (args.Automatic)
            return;

        var target = args.Target.Owner;
        var proto = ent.Comp.Default;
        if (TryComp<HumanoidProfileComponent>(target, out var humanoid) && ent.Comp.Species.TryGetValue(humanoid.Species, out var found))
            proto = found;

        if (proto is { } id)
            _polymorph.PolymorphEntity(target, id);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<PolymorphMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (args.Automatic)
            return;

        var target = args.Target.Owner;
        if (TryComp<PolymorphedEntityComponent>(target, out var polymorphed) && polymorphed.Parent != null)
            _polymorph.Revert((target, polymorphed));
        else if (Prototype(target)?.ID is { } id && ent.Comp.Reverts.TryGetValue(id, out var revert) && _polymorph.PolymorphEntity(target, revert) is { } body)
            EnsureComp<RandomHumanoidAppearanceComponent>(body); // it never had any appearance
    }
}

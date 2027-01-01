// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Systems;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class BloodMutationSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _bloodstream = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<BloodMutationComponent> ent, ref MutationAddedEvent args)
    {
        if (TryComp<BloodstreamComponent>(args.Target, out var blood))
            _bloodstream.ChangeBloodRefreshAmount((args.Target, blood), blood.BloodRefreshAmount * ent.Comp.Refresh);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<BloodMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (TryComp<BloodstreamComponent>(args.Target, out var blood))
            _bloodstream.ChangeBloodRefreshAmount((args.Target, blood), blood.BloodRefreshAmount / ent.Comp.Refresh);
    }

    [SubscribeLocalEvent]
    private void OnBleedModifier(Entity<BloodMutationComponent> ent, ref BleedModifierEvent args)
    {
        args.BleedAmount *= ent.Comp.Bleeding;
        args.BleedReductionAmount *= ent.Comp.Clotting;
    }
}

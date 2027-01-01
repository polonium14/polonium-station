// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Movement.Components;
using Content.Shared.Movement.Systems;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MaxZoomMutationSystem : EntitySystem
{
    [Dependency] private SharedContentEyeSystem _eye = default!;

    [SubscribeLocalEvent]
    private void OnAdded(Entity<MaxZoomMutationComponent> ent, ref MutationAddedEvent args)
    {
        if (!TryComp<ContentEyeComponent>(args.Target, out var eye))
            return;

        _eye.SetMaxZoom(args.Target, eye.MaxZoom * ent.Comp.Modifier, eye);
        _eye.SetZoom(args.Target, eye.MaxZoom, eye: eye);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<MaxZoomMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (!TryComp<ContentEyeComponent>(args.Target, out var eye))
            return;

        _eye.SetMaxZoom(args.Target, eye.MaxZoom / ent.Comp.Modifier, eye);
        _eye.SetZoom(args.Target, eye.MaxZoom, eye: eye);
    }
}

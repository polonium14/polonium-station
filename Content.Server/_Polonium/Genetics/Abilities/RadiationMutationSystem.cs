// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Radiation.Systems;
using Content.Shared.Mobs;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class RadiationMutationSystem : EntitySystem
{
    [Dependency] private RadiationSystem _radiation = default!;

    [SubscribeLocalEvent]
    private void OnStateChanged(Entity<RadiationMutationComponent> ent, ref MobStateChangedEvent args)
    {
        _radiation.SetSourceEnabled(ent.Owner, args.NewMobState != MobState.Dead);
    }
}

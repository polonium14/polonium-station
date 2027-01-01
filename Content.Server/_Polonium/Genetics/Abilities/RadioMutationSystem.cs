// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Radio.Components;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class RadioMutationSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnAdded(Entity<RadioMutationComponent> ent, ref MutationAddedEvent args)
    {
        var mob = args.Target.Owner;
        EnsureComp<IntrinsicRadioReceiverComponent>(mob);
        var active = EnsureComp<ActiveRadioComponent>(mob);
        if (!EnsureComp<IntrinsicRadioTransmitterComponent>(mob, out var transmitter))
            transmitter.Channels.Clear(); // it has the common channel by default

        ent.Comp.AddedActive.Clear();
        ent.Comp.AddedTransmitters.Clear();
        foreach (var channel in ent.Comp.Channels)
        {
            if (active.Channels.Add(channel))
                ent.Comp.AddedActive.Add(channel);
            if (transmitter.Channels.Add(channel))
                ent.Comp.AddedTransmitters.Add(channel);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<RadioMutationComponent> ent, ref MutationRemovedEvent args)
    {
        var mob = args.Target.Owner;
        if (TryComp<ActiveRadioComponent>(mob, out var active))
        {
            active.Channels.ExceptWith(ent.Comp.AddedActive);
            if (active.Channels.Count == 0)
            {
                RemComp(mob, active);
                RemComp<IntrinsicRadioReceiverComponent>(mob);
            }
        }

        if (TryComp<IntrinsicRadioTransmitterComponent>(mob, out var transmitter))
        {
            transmitter.Channels.ExceptWith(ent.Comp.AddedTransmitters);
            if (transmitter.Channels.Count == 0)
                RemComp(mob, transmitter);
        }
    }
}

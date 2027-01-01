// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Cloning.Events;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Mutations;

public sealed partial class ComponentMutationSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnAdded(Entity<ComponentMutationComponent> ent, ref MutationAddedEvent args)
    {
        var target = args.Target.Owner;
        ent.Comp.Applied.Clear();
        ent.Comp.Taken.Clear();

        var adding = new ComponentRegistry();
        foreach (var (name, entry) in ent.Comp.Added)
        {
            if (HasComp(target, entry.Component.GetType()))
                continue;

            adding[name] = entry;
            ent.Comp.Applied.Add(name);
        }
        EntityManager.AddComponents(target, adding);

        foreach (var (name, entry) in ent.Comp.Removed)
        {
            if (RemComp(target, entry.Component.GetType()))
                ent.Comp.Taken.Add(name);
        }
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<ComponentMutationComponent> ent, ref MutationRemovedEvent args)
    {
        var target = args.Target.Owner;

        // removed components get readded first incase that mattered
        var restoring = new ComponentRegistry();
        foreach (var name in ent.Comp.Taken)
        {
            restoring[name] = ent.Comp.Removed[name];
        }
        EntityManager.AddComponents(target, restoring, removeExisting: false);

        foreach (var name in ent.Comp.Applied)
        {
            RemComp(target, ent.Comp.Added[name].Component.GetType());
        }

        ent.Comp.Applied.Clear();
        ent.Comp.Taken.Clear();
    }

    /// <summary>
    /// Cloning copies some components of the original, but the clone doesn't have the mutation so it could never lose them.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnCloning(Entity<ComponentMutationComponent> ent, ref CloningEvent args)
    {
        foreach (var name in ent.Comp.Applied)
        {
            if (args.Settings.Components.Contains(name))
                RemComp(args.CloneUid, ent.Comp.Added[name].Component.GetType());
        }
    }
}

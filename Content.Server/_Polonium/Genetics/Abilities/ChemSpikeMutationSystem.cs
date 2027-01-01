// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions;
using Content.Shared.Administration.Logs;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Database;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.Projectiles;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Handles most things chemspike related.
/// </summary>
public sealed partial class ChemSpikeMutationSystem : EntitySystem
{
    [Dependency] private BloodstreamSystem _blood = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MutationSystem _mutation = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnShot(Entity<ChemSpikeMutationComponent> ent, ref MutationShotEvent args)
    {
        EnsureComp<ChemSpikeProjectileComponent>(args.Projectile).Mutation = ent;
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<ChemSpikeMutationComponent> ent, ref MutationRemovedEvent args)
    {
        if (ent.Comp.ActionEntity is { } action)
            _actions.RemoveProvidedAction(args.Target.Owner, ent.Owner, action);
        ent.Comp.Spike = null;
        ent.Comp.Victim = null;
    }

    [SubscribeLocalEvent]
    private void OnTransfer(Entity<ChemSpikeMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled || ent.Comp.Victim is not { } victim || ent.Comp.Spike is not { } spike)
            return;

        args.Handled = true;
        if (!TerminatingOrDeleted(victim) && _blood.FlushChemicals(args.Performer, ent.Comp.MaxQuantity) is { } removed)
        {
            _blood.TryAddToBloodstream(victim, removed);
            _adminLog.Add(LogType.Genetics,
                LogImpact.Medium,
                $"{args.Performer:user} sent chemicals to {victim:target} through a chem spike: {removed}");
        }

        // it can be used only once, even if there was nothing to send
        SetVictim(ent, null, null);
        QueueDel(spike);
    }

    [SubscribeLocalEvent]
    private void OnEmbedded(Entity<ChemSpikeProjectileComponent> ent, ref EmbedEvent args)
    {
        if (HasComp<BloodstreamComponent>(args.Embedded) && TryComp<ChemSpikeMutationComponent>(ent.Comp.Mutation, out var mutation))
            SetVictim((ent.Comp.Mutation.Value, mutation), args.Embedded, ent);
    }

    [SubscribeLocalEvent]
    private void OnDetached(Entity<ChemSpikeProjectileComponent> ent, ref EmbedDetachEvent args)
    {
        Unlink(ent);
    }

    [SubscribeLocalEvent]
    private void OnSpikeShutdown(Entity<ChemSpikeProjectileComponent> ent, ref ComponentShutdown args)
    {
        Unlink(ent);
    }

    private void Unlink(Entity<ChemSpikeProjectileComponent> ent)
    {
        // an older spike shouldn't break the link of a newer one
        if (TryComp<ChemSpikeMutationComponent>(ent.Comp.Mutation, out var mutation) && mutation.Spike == ent.Owner)
            SetVictim((ent.Comp.Mutation.Value, mutation), null, null);
    }

    private void SetVictim(Entity<ChemSpikeMutationComponent> ent, EntityUid? victim, EntityUid? spike)
    {
        if (TerminatingOrDeleted(ent) || _mutation.GetMutationTarget(ent.Owner) is not { } user || TerminatingOrDeleted(user))
            return;

        ent.Comp.Victim = victim;
        ent.Comp.Spike = spike;
        if (victim != null)
        {
            _actions.AddAction(user, ref ent.Comp.ActionEntity, ent.Comp.Action, container: ent.Owner);
            _popup.PopupEntity(Loc.GetString("mutation-chem-spike-linked"), user, user);
        }
        else
        {
            if (ent.Comp.ActionEntity is { } action)
                _actions.RemoveProvidedAction(user, ent.Owner, action);
            _popup.PopupEntity(Loc.GetString("mutation-chem-spike-lost"), user, user);
        }
    }
}

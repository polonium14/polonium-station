using Content.Server.Stack;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.EntityEffects;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mobs.Components;
using Content.Shared.Nuke;
using Content.Shared.Objectives.Components;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class EatItemMutationSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StackSystem _stack = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<EatItemMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        if (!_hands.TryGetActiveItem(user, out var held) || held is not { } item || !CanEat(ent, item))
        {
            _popup.PopupEntity(Loc.GetString(ent.Comp.FailedPopup), user, user);
            return;
        }

        args.Handled = true;

        var you = Loc.GetString("mutation-eat-item-you", ("item", item));
        var others = Loc.GetString("mutation-eat-item-others", ("user", Identity.Entity(user, EntityManager)), ("item", item));
        _popup.PopupEntity(you, others, user, user);
        _audio.PlayPvs(ent.Comp.Sound, user);
        _adminLog.Add(LogType.Genetics, LogImpact.Medium, $"{user:user} ate {item:item} using a mutation");

        if (TryComp<StackComponent>(item, out var stack))
            _stack.ReduceCount((item, stack), 1);
        else
            QueueDel(item);

        _effects.ApplyEffects(user, ent.Comp.Effects, user: user);
    }

    private bool CanEat(Entity<EatItemMutationComponent> ent, EntityUid item)
    {
        if (!_whitelist.CheckBoth(item, ent.Comp.Blacklist, ent.Comp.Whitelist))
            return false;

        // never destroy players, objectives and things that can't be dropped
        if (HasComp<UnremoveableComponent>(item)
            || HasComp<MobStateComponent>(item)
            || HasComp<MindContainerComponent>(item)
            || HasComp<NukeDiskComponent>(item)
            || HasComp<StealTargetComponent>(item))
        {
            return false;
        }

        // the contents would be lost, or worse, there could be somebody inside
        foreach (var container in _container.GetAllContainers(item))
        {
            if (container.ContainedEntities.Count > 0)
                return false;
        }

        return true;
    }
}

// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Gibbing;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class MartyrdomMutationSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private GibbingSystem _gibbing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    [SubscribeLocalEvent]
    private void OnStateChanged(Entity<MartyrdomMutationComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead || TerminatingOrDeleted(args.Target))
            return;

        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(args.Target).Coordinates, ent.Comp.Range))
        {
            if (mob.Owner == args.Target)
                continue;

            if (HasComp<BorgChassisComponent>(mob))
            {
                _popup.PopupEntity(Loc.GetString("mutation-martyrdom-borg"), mob, mob, PopupType.LargeCaution);
                _stun.TryUpdateParalyzeDuration(mob, ent.Comp.SiliconStun);
                continue;
            }

            _popup.PopupEntity(Loc.GetString("mutation-martyrdom-mob"), mob, mob, PopupType.LargeCaution);
            _stun.TryKnockdown(mob.Owner, ent.Comp.Knockdown);
            foreach (var (effect, duration) in ent.Comp.Effects)
            {
                _status.TryUpdateStatusEffectDuration(mob, effect, duration);
            }
        }

        // the brain and other organs are left behind, so the victim can still be brought back
        _gibbing.Gib(args.Target);
    }
}

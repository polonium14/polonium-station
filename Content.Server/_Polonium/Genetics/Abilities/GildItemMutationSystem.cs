using Content.Shared._Polonium.Genetics.Abilities;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class GildItemMutationSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<GildItemMutationComponent> ent, ref MutationEntityActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        if (HasComp<GildedComponent>(args.Target))
        {
            _popup.PopupEntity(Loc.GetString("mutation-midas-touch-already"), user, user);
            return;
        }

        args.Handled = true;
        if (_random.Prob(ent.Comp.MisfireChance))
        {
            _popup.PopupEntity(Loc.GetString("mutation-midas-touch-misfire"), user, user, PopupType.MediumCaution);
            EnsureComp<GildedComponent>(user);
            return;
        }

        _popup.PopupEntity(Loc.GetString("mutation-midas-touch-you", ("item", args.Target)), user, user);
        EnsureComp<GildedComponent>(args.Target);
    }

    // the user goes back to normal with the mutation, gold items stay
    [SubscribeLocalEvent]
    private void OnRemoved(Entity<GildItemMutationComponent> ent, ref MutationRemovedEvent args)
    {
        RemComp<GildedComponent>(args.Target);
    }
}

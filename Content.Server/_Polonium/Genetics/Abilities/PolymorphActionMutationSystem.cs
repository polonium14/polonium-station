using Content.Server.Polymorph.Systems;
using Content.Shared.IdentityManagement;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class PolymorphActionMutationSystem : EntitySystem
{
    [Dependency] private PolymorphSystem _polymorph = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<PolymorphActionMutationComponent> ent, ref MutationInstantActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        var user = args.Performer;
        if (ent.Comp.Popup is { } popup)
        {
            var msg = Loc.GetString(popup, ("user", Identity.Entity(user, EntityManager)));
            _popup.PopupCoordinates(msg, Transform(user).Coordinates, PopupType.MediumCaution);
        }

        _polymorph.PolymorphEntity(user, ent.Comp.Polymorph);
    }
}

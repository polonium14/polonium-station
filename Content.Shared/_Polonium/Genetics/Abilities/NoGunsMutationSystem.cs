using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared._Polonium.Genetics.Abilities;

public sealed partial class NoGunsMutationSystem : EntitySystem
{
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnShotAttempted(Entity<NoGunsMutationComponent> ent, ref ShotAttemptedEvent args)
    {
        args.Cancel();
        _popup.PopupCursor(Loc.GetString(ent.Comp.Popup), args.User);
    }
}

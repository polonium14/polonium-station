using Content.Shared.Damage.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class SelfDamageMutationSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damage = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    [SubscribeLocalEvent]
    private void OnShot(Entity<SelfDamageMutationComponent> ent, ref MutationShotEvent args)
    {
        if (!_random.Prob(ent.Comp.Chance))
            return;

        _damage.ChangeDamage(args.User, ent.Comp.Damage, ignoreResistances: true, origin: args.User);
        if (ent.Comp.Popup is { } popup)
            _popup.PopupEntity(Loc.GetString(popup), args.User, args.User, PopupType.MediumCaution);
    }
}

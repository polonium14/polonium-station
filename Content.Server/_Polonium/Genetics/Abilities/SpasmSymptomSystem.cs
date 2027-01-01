using Content.Server._Polonium.Genetics.Mutations;
using Content.Server.Weapons.Melee;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class SpasmSymptomSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MeleeWeaponSystem _melee = default!;
    [Dependency] private MobStateSystem _mob = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    [SubscribeLocalEvent]
    private void OnSymptom(Entity<SpasmSymptomComponent> ent, ref MutationSymptomEvent args)
    {
        var target = args.Target;
        switch (_random.Next(4))
        {
            case 0:
                _popup.PopupEntity(Loc.GetString("mutation-spasm-leg"), target, target);
                _throwing.TryThrow(target, _random.NextAngle().ToVec(), ent.Comp.JumpSpeed, playSound: false);
                break;
            case 1:
                if (!_hands.TryGetActiveItem(target, out var item) || !_hands.TryDrop(target, item.Value))
                    break;

                _popup.PopupEntity(Loc.GetString("mutation-spasm-throw"), target, target);
                _throwing.TryThrow(item.Value, _random.NextAngle().ToVec() * 2f, ent.Comp.ThrowSpeed, target);
                break;
            case 2:
                Attack(ent, target, target);
                break;
            case 3:
                foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(Transform(target).Coordinates, ent.Comp.AttackRange))
                {
                    if (mob.Owner == target || !_mob.IsAlive(mob, mob.Comp))
                        continue;

                    Attack(ent, target, mob);
                    break;
                }
                break;
        }
    }

    private void Attack(Entity<SpasmSymptomComponent> ent, EntityUid user, EntityUid target)
    {
        if (!_melee.TryGetWeapon(user, out var uid, out var weapon))
            return;

        _popup.PopupEntity(Loc.GetString("mutation-spasm-arm"), user, user);
        _melee.AttemptLightAttack(user, uid, weapon, target);
    }
}

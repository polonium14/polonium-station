using Content.Shared.Damage.Systems;
using Content.Shared.Damage;

namespace Content.Shared._Polonium.Genetics.Infusion;

public sealed partial class BackArmorSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnDamageModify(Entity<BackArmorComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Origin is not { } origin || origin == ent.Owner || TerminatingOrDeleted(origin))
            return;

        var mob = _transform.GetMapCoordinates(ent);
        var attacker = _transform.GetMapCoordinates(origin);
        if (mob.MapId != attacker.MapId)
            return;

        var direction = attacker.Position - mob.Position;
        var facing = _transform.GetWorldRotation(ent).ToWorldVec();
        if (System.Numerics.Vector2.Dot(direction, facing) >= 0f)
            return;

        var damage = new DamageSpecifier(args.Damage);
        foreach (var (type, amount) in args.Damage.DamageDict)
        {
            // healing isn't an attack
            if (amount > 0)
                damage.DamageDict[type] = amount * ent.Comp.Coefficient;
        }
        args.Damage = damage;
    }
}

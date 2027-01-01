using Content.Shared._Polonium.Xenobiology.Effects;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Effects;

public sealed partial class RewindSystem : EntityEffectSystem<DamageableComponent, Rewind>
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly List<Entity<RewindComponent>> _ending = new();

    protected override void Effect(Entity<DamageableComponent> entity, ref EntityEffectEvent<Rewind> args)
    {
        var rewind = EnsureComp<RewindComponent>(entity);
        rewind.EndsAt = _timing.CurTime + args.Effect.Delay;
        rewind.Coordinates = Transform(entity).Coordinates;
        rewind.Damage = _damageable.GetAllDamage(entity.AsNullable());
        rewind.Effect = args.Effect.Effect;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _ending.Clear();
        var query = EntityQueryEnumerator<RewindComponent>();
        while (query.MoveNext(out var uid, out var rewind))
        {
            if (_timing.CurTime >= rewind.EndsAt)
                _ending.Add((uid, rewind));
        }

        foreach (var ent in _ending)
        {
            GoBack(ent);
        }
    }

    private void GoBack(Entity<RewindComponent> ent)
    {
        RemComp(ent, ent.Comp);

        // The shuttle it stood on may be gone by now.
        if (ent.Comp.Coordinates.IsValid(EntityManager))
        {
            Spawn(ent.Comp.Effect, Transform(ent).Coordinates);
            _transform.SetCoordinates(ent, ent.Comp.Coordinates);
            Spawn(ent.Comp.Effect, ent.Comp.Coordinates);
        }

        var healing = new DamageSpecifier();
        foreach (var (type, amount) in _damageable.GetAllDamage(ent.Owner).DamageDict)
        {
            var gained = amount - ent.Comp.Damage.DamageDict.GetValueOrDefault(type);
            if (gained > FixedPoint2.Zero)
                healing.DamageDict[type] = -gained;
        }

        if (!healing.Empty)
            _damageable.TryChangeDamage(ent.Owner, healing, true, interruptsDoAfters: false);
    }
}

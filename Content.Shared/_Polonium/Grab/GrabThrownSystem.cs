// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Effects;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Robust.Shared.Network;
using Robust.Shared.Physics.Events;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// Throws mobs and handles what happens when they hit something.
/// </summary>
public sealed partial class GrabThrownSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    private static readonly ProtoId<DamageTypePrototype> ImpactDamage = "Blunt";

    /// <summary>
    /// Kinetic energy that gives one point of blunt damage to whoever is hit.
    /// </summary>
    private const float EnergyPerDamage = 300f;

    /// <summary>
    /// Kinetic energy that costs the thrown mob one point of stamina.
    /// </summary>
    private const float EnergyPerStamina = 200f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GrabThrownComponent, StartCollideEvent>(OnCollide);
        SubscribeLocalEvent<GrabThrownComponent, StopThrowEvent>(OnStopThrow);
    }

    private void OnCollide(Entity<GrabThrownComponent> ent, ref StartCollideEvent args)
    {
        if (_net.IsClient || !args.OtherFixture.Hard || !HasComp<ThrownItemComponent>(ent))
            return;

        if (!ent.Comp.Ignored.Add(args.OtherEntity))
            return;

        var energy = 0.5f * args.OurBody.Mass * args.OurBody.LinearVelocity.LengthSquared();
        var damage = new DamageSpecifier();
        damage.DamageDict.Add(ImpactDamage, MathF.Floor(energy / EnergyPerDamage));

        _damageable.TryChangeDamage(args.OtherEntity, damage);
        _stamina.TakeStaminaDamage(ent, MathF.Floor(energy / EnergyPerStamina));
        _stun.TryCrawling(args.OtherEntity);
        _color.RaiseEffect(Color.Red, new List<EntityUid> { ent }, Filter.Pvs(ent, entityManager: EntityManager));
    }

    private void OnStopThrow(Entity<GrabThrownComponent> ent, ref StopThrowEvent args)
    {
        if (_net.IsClient)
            return;

        if (ent.Comp.LandDamage is { } damage && HasComp<DamageableComponent>(ent))
            _damageable.TryChangeDamage(ent.Owner, damage);

        RemCompDeferred<GrabThrownComponent>(ent);
    }

    /// <summary>
    /// Knocks a mob down and throws it.
    /// </summary>
    /// <param name="uid">Who is thrown.</param>
    /// <param name="thrower">Who throws. The thrown mob does not hit them.</param>
    /// <param name="direction">The direction and distance of the throw.</param>
    /// <param name="speed">How fast the mob flies.</param>
    /// <param name="landDamage">Damage the mob takes when it lands.</param>
    /// <param name="dropItems">Whether the mob drops what it holds.</param>
    public void Throw(EntityUid uid,
        EntityUid thrower,
        Vector2 direction,
        float speed,
        DamageSpecifier? landDamage = null,
        bool dropItems = false)
    {
        var comp = EnsureComp<GrabThrownComponent>(uid);
        comp.Ignored.Add(thrower);
        comp.LandDamage = landDamage;

        _stun.TryCrawling(uid, drop: dropItems);
        // Without a throw nothing would end it, and the next unrelated throw would hurt.
        if (!_throwing.TryThrow(uid, direction, speed, thrower, animated: false))
            RemComp<GrabThrownComponent>(uid);
    }
}

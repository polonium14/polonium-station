using Content.Shared._Polonium.Xenobiology;
using Content.Shared._Polonium.Xenobiology.Crossbreeds;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.EntityEffects;
using Content.Shared.Examine;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Traits that transformative crossbreeds give to slimes.
/// </summary>
public sealed partial class XenoSlimeTraitSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedEntityEffectsSystem _effects = default!;

    private readonly List<(EntityUid Uid, SlimeTraitPrototype Trait)> _due = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<XenoSlimeTraitComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<XenoSlimeTraitComponent, GetMeleeDamageEvent>(OnGetDamage);
        SubscribeLocalEvent<XenoSlimeTraitComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<XenoSlimeTraitComponent, XenoSlimeLatchedEvent>(OnLatched);
        SubscribeLocalEvent<XenoSlimeTraitComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<XenoSlimeTraitComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _due.Clear();
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<XenoSlimeTraitComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextEffects)
                continue;

            var trait = _prototype.Index(comp.Trait);
            comp.NextEffects = now + trait.Interval;
            if (trait.Effects.Length > 0 && !_mobState.IsDead(uid) && !_container.IsEntityInContainer(uid))
                _due.Add((uid, trait));
        }

        foreach (var (uid, trait) in _due)
        {
            if (!TerminatingOrDeleted(uid))
                _effects.ApplyEffects(uid, trait.Effects, 1f, uid);
        }
    }

    /// <summary>
    /// The trait of a slime, or null if it has none.
    /// </summary>
    public SlimeTraitPrototype? GetTrait(EntityUid uid)
    {
        return TryComp<XenoSlimeTraitComponent>(uid, out var comp) ? _prototype.Index(comp.Trait) : null;
    }

    /// <summary>
    /// Gives a trait to a slime that has none yet.
    /// </summary>
    /// <returns>False if the slime already has a trait.</returns>
    public bool SetTrait(Entity<XenoSlimeComponent> ent, SlimeTraitPrototype trait)
    {
        if (HasComp<XenoSlimeTraitComponent>(ent))
            return false;

        var comp = AddComp<XenoSlimeTraitComponent>(ent);
        comp.Trait = trait.ID;
        comp.NextEffects = _timing.CurTime + trait.Interval;
        ent.Comp.Extracts += trait.ExtraExtracts;
        EntityManager.AddComponents(ent, trait.Components);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
        return true;
    }

    private void OnExamined(Entity<XenoSlimeTraitComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString(_prototype.Index(ent.Comp.Trait).Description));
    }

    private void OnGetDamage(Entity<XenoSlimeTraitComponent> ent, ref GetMeleeDamageEvent args)
    {
        args.Damage *= _prototype.Index(ent.Comp.Trait).DamageMultiplier;
    }

    private void OnMeleeHit(Entity<XenoSlimeTraitComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.User != ent.Owner)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (HasComp<MobStateComponent>(hit))
                Attack(ent, hit);
        }
    }

    private void OnLatched(Entity<XenoSlimeTraitComponent> ent, ref XenoSlimeLatchedEvent args)
    {
        Attack(ent, args.Victim);
    }

    private void Attack(Entity<XenoSlimeTraitComponent> ent, EntityUid target)
    {
        _effects.ApplyEffects(target, _prototype.Index(ent.Comp.Trait).AttackEffects, 1f, ent);
    }

    private void OnDamageModify(Entity<XenoSlimeTraitComponent> ent, ref DamageModifyEvent args)
    {
        if (_prototype.Index(ent.Comp.Trait).Armor is { } armor)
            args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, armor);
    }

    private void OnRefreshSpeed(Entity<XenoSlimeTraitComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(_prototype.Index(ent.Comp.Trait).SpeedMultiplier);
    }
}

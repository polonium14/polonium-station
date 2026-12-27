using System.Linq;
using Content.Server._Polonium.Explosion;
using Content.Shared._ES.PainFlash.Components;
using Content.Shared._Polonium.GunDeathmatch;
using Content.Shared.Damage.Systems;
using Content.Shared.DamageOverlay;
using Content.Shared.Mobs;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.GunDeathmatch;

public sealed partial class GunDeathmatchSystem
{
    private static readonly TimeSpan BlastMemory = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Who fired what has just exploded. The projectile is gone by the time the explosion hurts anyone.
    /// </summary>
    private readonly Dictionary<EntityUid, (EntityUid Shooter, TimeSpan Time)> _blasts = [];

    private void InitializeDamage()
    {
        SubscribeLocalEvent<ExplosionQueueingEvent>(OnExplosionQueueing);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, ExplosionHittingEvent>(OnExplosionHitting);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, DamageDealtEvent>(OnDamageDealt, before: [typeof(DamageableSystem)]);
        SubscribeLocalEvent<GunDeathmatchBodyComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    private void OnExplosionQueueing(ref ExplosionQueueingEvent args)
    {
        if (TryComp<ProjectileComponent>(args.Cause, out var projectile) && HasComp<GunDeathmatchBodyComponent>(projectile.Shooter))
            _blasts[args.Cause] = (projectile.Shooter.Value, Timing.CurTime);
    }

    private void ForgetBlasts()
    {
        foreach (var (cause, blast) in _blasts)
        {
            if (Timing.CurTime - blast.Time > BlastMemory)
                _blasts.Remove(cause);
        }
    }

    private void OnExplosionHitting(Entity<GunDeathmatchBodyComponent> ent, ref ExplosionHittingEvent args)
    {
        if (args.Cause is { } cause && _blasts.TryGetValue(cause, out var blast))
            ent.Comp.IncomingBlast = (Timing.CurTick, blast.Shooter);
    }

    private void OnAttacked(Entity<GunDeathmatchBodyComponent> ent, ref AttackedEvent args)
    {
        if (TryComp<GunDeathmatchFighterComponent>(args.User, out var fighter))
            EndProtection((args.User, fighter));

        if (TryComp<GunDeathmatchBodyComponent>(args.User, out var attacker))
            attacker.FoughtAt = Timing.CurTime;

        if (!TryComp<GunDeathmatchWeaponComponent>(args.Used, out var weapon))
            return;

        var kind = weapon.Knife ? GunDeathmatchHitKind.Knife : GunDeathmatchHitKind.Finale;
        ent.Comp.IncomingMelee = (Timing.CurTick, args.User, kind);
    }

    private void OnDamageModify(Entity<GunDeathmatchBodyComponent> ent, ref DamageModifyEvent args)
    {
        if (args.Origin != null || GetBlastShooter(ent) is not { } shooter || !TryGetMatch(out var match))
            return;

        if (AreTeammates(ent, shooter))
        {
            args.Damage *= 0;
            return;
        }

        if (shooter != ent.Owner)
            return;

        var total = args.Damage.GetTotal().Float();
        if (total > match.Value.Comp1.OwnBlastLimit)
            args.Damage *= match.Value.Comp1.OwnBlastLimit / total;
    }

    private EntityUid? GetBlastShooter(GunDeathmatchBodyComponent body)
    {
        return body.IncomingBlast is { } blast && blast.Tick == Timing.CurTick ? blast.Shooter : null;
    }

    private void OnDamageDealt(Entity<GunDeathmatchBodyComponent> ent, ref DamageDealtEvent args)
    {
        if (!args.AnyPositive || !TryGetMatch(out var match))
            return;

        ent.Comp.FoughtAt = Timing.CurTime;
        ForgetHits(ent, match.Value.Comp1);

        var origin = args.Origin ?? GetBlastShooter(ent);
        var kind = ent.Comp.IncomingMelee is { } melee && melee.Tick == Timing.CurTick && melee.User == origin
            ? melee.Kind
            : GunDeathmatchHitKind.Weapon;
        ent.Comp.IncomingMelee = null;
        ent.Comp.IncomingBlast = null;

        // A rocket does more damage than there is health, which would make up for the lack of an assist.
        var damage = MathF.Min(args.Total.Float(), GetHealth(ent) ?? 0f);
        var attacker = CompOrNull<GunDeathmatchBodyComponent>(origin);
        ent.Comp.Hits.Add(new GunDeathmatchHit(attacker?.Player, damage, kind, GetWeapon(attacker, kind), Timing.CurTime));
    }

    private void ForgetHits(GunDeathmatchBodyComponent body, GunDeathmatchRuleComponent rule)
    {
        var forgotten = Timing.CurTime - rule.HitMemory;
        body.Hits.RemoveAll(hit => hit.Time < forgotten);
    }

    private static EntProtoId? GetWeapon(GunDeathmatchBodyComponent? attacker, GunDeathmatchHitKind kind)
    {
        // Whoever has something to throw has no gun.
        return kind == GunDeathmatchHitKind.Weapon && attacker?.Step?.Thrown is { } thrown ? thrown.Weapon : attacker?.StepWeapon;
    }

    /// <summary>
    /// Damage the body can still take. Null if it is dead.
    /// </summary>
    private float? GetHealth(EntityUid body)
    {
        if (!IsFighting(body) || !_thresholds.TryGetDeadThreshold(body, out var threshold))
            return null;

        return MathF.Max((threshold.Value - _damageable.GetTotalDamage(body)).Float(), 0f);
    }

    private void OnMobStateChanged(Entity<GunDeathmatchBodyComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead
            || !TryGetMatch(out var match)
            || !match.Value.Comp1.Contestants.TryGetValue(ent.Comp.Player, out var victim)
            || victim.Body != ent.Owner)
            return;

        AddLitter(ent, match.Value.Comp1.BodyTime);
        _bloodstream.TryBleedOut(ent.Owner, match.Value.Comp1.DeathBlood);

        // The red screen would hide who did it, and a new life starts too soon for it to fade.
        RemComp<DamageOverlayComponent>(ent);
        RemComp<ESPainFlashComponent>(ent);

        if (match.Value.Comp1.Winner != null)
            return;

        ForgetHits(ent, match.Value.Comp1);
        ReportKill(match.Value, victim, FindKiller(match.Value.Comp1, ent.Comp.Hits, victim.Id), ent.Comp.Hits);
    }

    /// <summary>
    /// Whoever landed the last hit. If nobody did, as with bleeding out or leaving the body, it is the last enemy who hurt the victim.
    /// </summary>
    private static GunDeathmatchContestant? FindKiller(GunDeathmatchRuleComponent rule, List<GunDeathmatchHit> hits, NetUserId victim)
    {
        if (hits.Count == 0 || hits[^1].Attacker == victim)
            return null;

        var enemy = hits.LastOrDefault(hit => hit.Attacker is { } attacker && attacker != victim).Attacker;
        return enemy is { } id ? rule.Contestants.GetValueOrDefault(id) : null;
    }
}

using Content.Shared.GameTicking;
using Content.Shared._Shitmed.Medical.Surgery.Wounds.Components;
using Content.Shared.Body;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Hitscan.Components;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Hitscan.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Forensics;

/// <summary>
/// Keeps a log of hits on every limb. The weapon is known only to the event raised just before the damage, so it is
/// remembered until the limb takes that damage in the same tick.
/// </summary>
public sealed partial class WoundLogSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private IGameTiming _timing = default!;

    private static readonly ProtoId<DamageGroupPrototype> Brute = "Brute";
    private static readonly ProtoId<DamageGroupPrototype> Burn = "Burn";
    private static readonly ProtoId<DamageTypePrototype> Blunt = "Blunt";

    /// <summary>
    /// The oldest entries of a limb drop out past this many.
    /// </summary>
    private const int MaxEntries = 15;

    /// <summary>
    /// Smaller damage is not worth an entry.
    /// </summary>
    private static readonly FixedPoint2 MinDamage = 1;

    private Hit _lastHit;

    private readonly record struct Hit(EntityUid Target, GameTick Tick, string Source, bool Gunshot);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BodyComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<BodyComponent, ThrowHitByEvent>(OnThrownAt);
        SubscribeLocalEvent<ProjectileComponent, BeforeProjectileHitEvent>(OnProjectileHit);
        SubscribeLocalEvent<HitscanAmmoComponent, HitscanRaycastFiredEvent>(OnHitscanHit, before: [typeof(HitscanBasicDamageSystem)]);
        SubscribeLocalEvent<OrganComponent, DamageDealtEvent>(OnLimbDamaged);
        SubscribeLocalEvent<MobStateChangedEvent>(OnMobStateChanged);
    }

    /// <summary>
    /// The hits a limb took, the oldest first.
    /// </summary>
    public IReadOnlyList<WoundLogEntry> GetEntries(EntityUid limb)
    {
        return CompOrNull<WoundLogComponent>(limb)?.Entries ?? [];
    }

    /// <summary>
    /// Round time of the body's death, or null if nobody saw it die.
    /// </summary>
    public TimeSpan? GetTimeOfDeath(EntityUid body)
    {
        return CompOrNull<DeathRecordComponent>(body)?.DiedAt;
    }

    public bool IsAutopsied(EntityUid body)
    {
        return CompOrNull<DeathRecordComponent>(body)?.Autopsied ?? false;
    }

    /// <summary>
    /// The body will not give another report until it lives and dies again.
    /// </summary>
    public void MarkAutopsied(EntityUid body)
    {
        EnsureComp<DeathRecordComponent>(body).Autopsied = true;
    }

    private void OnMobStateChanged(MobStateChangedEvent args)
    {
        if (!HasComp<BodyComponent>(args.Target))
            return;

        if (args.NewMobState == MobState.Dead)
        {
            var record = EnsureComp<DeathRecordComponent>(args.Target);
            record.DiedAt = _ticker.RoundDuration();
            record.Autopsied = false;
        }
        else
        {
            RemComp<DeathRecordComponent>(args.Target);
        }
    }

    private void OnAttacked(Entity<BodyComponent> ent, ref AttackedEvent args)
    {
        // An unarmed attacker is their own weapon, and the report must not name them.
        var source = args.Used == args.User ? Loc.GetString("wound-log-unarmed") : Name(args.Used);
        Remember(ent, source);
    }

    private void OnThrownAt(Entity<BodyComponent> ent, ref ThrowHitByEvent args)
    {
        Remember(ent, Loc.GetString("wound-log-thrown", ("item", args.Thrown)));
    }

    private void OnProjectileHit(Entity<ProjectileComponent> ent, ref BeforeProjectileHitEvent args)
    {
        if (TryComp<BallisticTraceComponent>(ent, out var trace))
            Remember(args.Target, Loc.GetString("wound-log-bullet", ("round", trace.Round), ("signature", trace.Signature)), true);
        else
            Remember(args.Target, Name(ent));
    }

    private void OnHitscanHit(Entity<HitscanAmmoComponent> ent, ref HitscanRaycastFiredEvent args)
    {
        if (args.Data.HitEntity is { } target)
            Remember(target, Name(ent));
    }

    private void Remember(EntityUid target, string source, bool gunshot = false)
    {
        _lastHit = new Hit(target, _timing.CurTick, source, gunshot);
    }

    private void OnLimbDamaged(Entity<OrganComponent> ent, ref DamageDealtEvent args)
    {
        if (ent.Comp.Body is not { } body || !HasComp<WoundableComponent>(ent))
            return;

        var known = _lastHit.Target == body && _lastHit.Tick == _timing.CurTick;
        string? source = known ? _lastHit.Source : null;

        var brute = GetPositive(args.Damage, Brute);
        if (brute >= MinDamage)
        {
            var blunt = args.Damage.DamageDict.GetValueOrDefault(Blunt);
            LocId kind = known && _lastHit.Gunshot
                ? "wound-log-kind-gunshot"
                : blunt * 2 >= brute ? "wound-log-kind-blunt" : "wound-log-kind-sharp";
            AddEntry(ent, kind, source, brute);
        }

        var burn = GetPositive(args.Damage, Burn);
        if (burn >= MinDamage)
            AddEntry(ent, "wound-log-kind-burn", source, burn);
    }

    private FixedPoint2 GetPositive(DamageSpecifier damage, ProtoId<DamageGroupPrototype> group)
    {
        var total = FixedPoint2.Zero;
        foreach (var type in ProtoMan.Index(group).DamageTypes)
        {
            if (damage.DamageDict.TryGetValue(type, out var amount) && amount > 0)
                total += amount;
        }

        return total;
    }

    private void AddEntry(EntityUid limb, LocId kind, string? source, FixedPoint2 damage)
    {
        var entries = EnsureComp<WoundLogComponent>(limb).Entries;
        var time = _ticker.RoundDuration();

        // Burning and the like hurts every tick, that is one long wound and not fifteen that push out the rest.
        if (source == null && entries.Count > 0 && entries[^1] is { Source: null } last && last.Kind == kind)
        {
            entries[^1] = last with { Damage = last.Damage + damage };
            return;
        }

        entries.Add(new WoundLogEntry(time, kind, source, damage));
        if (entries.Count > MaxEntries)
            entries.RemoveAt(0);
    }
}

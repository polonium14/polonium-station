using Content.Shared.Actions.Events;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Item;
using Content.Shared.Projectiles;
using Content.Shared.Throwing;
using Content.Shared._Polonium.Weapons.Hitscan;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Physics.Events;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.GunDeathmatch;

public abstract partial class SharedGunDeathmatchSystem : EntitySystem
{
    [Dependency] protected IGameTiming Timing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunDeathmatchFighterComponent, PickupAttemptEvent>(OnPickupAttempt);
        SubscribeLocalEvent<GunDeathmatchFighterComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
        SubscribeLocalEvent<GunDeathmatchFighterComponent, SelfBeforeGunShotEvent>(OnBeforeShot);
        SubscribeLocalEvent<GunDeathmatchFighterComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<GunDeathmatchFighterComponent, HitscanPassAttemptEvent>(OnHitscanPass);
        SubscribeLocalEvent<GunDeathmatchFighterComponent, DisarmAttemptEvent>(OnDisarmAttempt);
    }

    // The match puts weapons into hands itself and skips this check, everything else stays on the floor.
    private void OnPickupAttempt(Entity<GunDeathmatchFighterComponent> ent, ref PickupAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnBeforeDamage(Entity<GunDeathmatchFighterComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (args.Damage.AnyPositive() && (IsProtected(ent) || AreTeammates(ent, args.Origin)))
            args.Cancelled = true;
    }

    private void OnPreventCollide(Entity<GunDeathmatchFighterComponent> ent, ref PreventCollideEvent args)
    {
        if (ent.Comp.Team == null)
            return;

        var attacker = CompOrNull<ProjectileComponent>(args.OtherEntity)?.Shooter ?? CompOrNull<ThrownItemComponent>(args.OtherEntity)?.Thrower;
        if (AreTeammates(ent, attacker))
            args.Cancelled = true;
    }

    private void OnHitscanPass(Entity<GunDeathmatchFighterComponent> ent, ref HitscanPassAttemptEvent args)
    {
        if (AreTeammates(ent, args.Shooter))
            args.Passes = true;
    }

    // A shove tires, and a few of them would knock a teammate down.
    private void OnDisarmAttempt(Entity<GunDeathmatchFighterComponent> ent, ref DisarmAttemptEvent args)
    {
        if (AreTeammates(ent, args.DisarmerUid))
            args.Cancelled = true;
    }

    private void OnBeforeShot(Entity<GunDeathmatchFighterComponent> ent, ref SelfBeforeGunShotEvent args)
    {
        EndProtection(ent);
    }

    /// <summary>
    /// The weapon of a level in this match, counted from 1.
    /// </summary>
    public static EntProtoId GetWeapon(GunDeathmatchMatchComponent match, int level, ProtoId<GunDeathmatchTeamPrototype>? team)
    {
        foreach (var status in match.Teams)
        {
            if (status.Team == team)
                return status.Weapons[level - 1];
        }

        return match.Weapons[level - 1];
    }

    /// <summary>
    /// Whether the two are different fighters of the same team.
    /// </summary>
    public bool AreTeammates(EntityUid fighter, EntityUid? other)
    {
        return fighter != other
            && CompOrNull<GunDeathmatchFighterComponent>(fighter)?.Team is { } team
            && CompOrNull<GunDeathmatchFighterComponent>(other)?.Team == team;
    }

    public bool IsProtected(GunDeathmatchFighterComponent fighter)
    {
        return Timing.CurTime < fighter.ProtectedUntil;
    }

    protected void EndProtection(Entity<GunDeathmatchFighterComponent> ent)
    {
        if (!IsProtected(ent))
            return;

        ent.Comp.ProtectedUntil = TimeSpan.Zero;
        Dirty(ent);
    }
}

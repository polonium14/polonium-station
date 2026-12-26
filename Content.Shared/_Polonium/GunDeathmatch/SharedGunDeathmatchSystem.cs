using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Item;
using Content.Shared.Weapons.Ranged.Events;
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
    }

    // The match puts weapons into hands itself and skips this check, everything else stays on the floor.
    private void OnPickupAttempt(Entity<GunDeathmatchFighterComponent> ent, ref PickupAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnBeforeDamage(Entity<GunDeathmatchFighterComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (IsProtected(ent) && args.Damage.AnyPositive())
            args.Cancelled = true;
    }

    private void OnBeforeShot(Entity<GunDeathmatchFighterComponent> ent, ref SelfBeforeGunShotEvent args)
    {
        EndProtection(ent);
    }

    /// <summary>
    /// The weapon of a level in this match, counted from 1.
    /// </summary>
    public static EntProtoId GetWeapon(GunDeathmatchMatchComponent match, int level)
    {
        return match.Weapons[level - 1];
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

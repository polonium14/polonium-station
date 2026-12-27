using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Components;

namespace Content.Server._Polonium.Projectiles;

/// <summary>
/// Makes projectiles in the air forget their shooter and weapon once those are deleted.
/// Otherwise the server logs an error every time it tries to tell a client about an entity that is gone.
/// </summary>
public sealed class DeletedShooterSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GunComponent, EntityTerminatingEvent>(OnGunTerminating);
        SubscribeLocalEvent<MobStateComponent, EntityTerminatingEvent>(OnMobTerminating);
    }

    private void OnGunTerminating(Entity<GunComponent> ent, ref EntityTerminatingEvent args)
    {
        Forget(ent);
    }

    private void OnMobTerminating(Entity<MobStateComponent> ent, ref EntityTerminatingEvent args)
    {
        Forget(ent);
    }

    private void Forget(EntityUid gone)
    {
        var query = EntityQueryEnumerator<ProjectileComponent>();
        while (query.MoveNext(out var uid, out var projectile))
        {
            if (projectile.Shooter != gone && projectile.Weapon != gone || TerminatingOrDeleted(uid))
                continue;

            if (projectile.Shooter == gone)
                projectile.Shooter = null;

            // Some projectiles only hit while they have a weapon, so the shooter stands in for it.
            if (projectile.Weapon == gone)
                projectile.Weapon = projectile.Shooter;

            Dirty(uid, projectile);
        }
    }
}

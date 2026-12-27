using Content.Server.Weapons.Ranged.Systems;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Polonium.Genetics.Abilities;

public sealed partial class ShotMutationSystem : EntitySystem
{
    [Dependency] private GunSystem _gun = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    [SubscribeLocalEvent]
    private void OnAction(Entity<ShotMutationComponent> ent, ref MutationWorldActionEvent args)
    {
        if (args.Handled)
            return;

        var user = args.Performer;
        var origin = _transform.GetMapCoordinates(user);
        var target = _transform.ToMapCoordinates(args.Target);
        var direction = target.Position - origin.Position;
        if (origin.MapId != target.MapId || direction.LengthSquared() < 0.01f)
            return;

        args.Handled = true;
        var projectile = Spawn(ent.Comp.Projectile, origin);
        _gun.ShootProjectile(projectile, direction, _physics.GetMapLinearVelocity(user), user, user, ent.Comp.Speed);
        _adminLog.Add(LogType.Genetics, LogImpact.Low, $"{user:user} shot {projectile:projectile} using the mutation {ent.Owner:mutation}");

        var ev = new MutationShotEvent(user, projectile);
        RaiseLocalEvent(ent, ref ev);
    }
}

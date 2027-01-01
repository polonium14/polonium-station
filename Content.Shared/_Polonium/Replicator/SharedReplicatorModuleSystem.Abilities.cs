using Content.Shared._Polonium.Replicator.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Replicator;

public abstract partial class SharedReplicatorModuleSystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StealthSystem _stealth = default!;

    private void InitializeAbilities()
    {
        SubscribeLocalEvent<ReplicatorModulesComponent, MeleeAttackEvent>(OnMeleeAttack);
        SubscribeLocalEvent<ReplicatorModulesComponent, SelfBeforeGunShotEvent>(OnGunShot);
        SubscribeLocalEvent<ReplicatorModulesComponent, ReplicatorDashActionEvent>(OnDash);
        SubscribeLocalEvent<ReplicatorSprintRevealComponent, MoveEvent>(OnSprintMove);
    }

    private void OnMeleeAttack(Entity<ReplicatorModulesComponent> ent, ref MeleeAttackEvent args)
    {
        Reveal(ent);
    }

    private void OnGunShot(Entity<ReplicatorModulesComponent> ent, ref SelfBeforeGunShotEvent args)
    {
        Reveal(ent);
    }

    private void OnDash(Entity<ReplicatorModulesComponent> ent, ref ReplicatorDashActionEvent args)
    {
        if (args.Handled || !TryComp<PhysicsComponent>(ent, out var physics))
            return;

        var direction = physics.LinearVelocity.LengthSquared() > 0.01f
            ? physics.LinearVelocity.Normalized()
            : _transform.GetWorldRotation(ent).ToWorldVec();

        _physics.SetLinearVelocity(ent, direction * args.Speed, body: physics);
        _audio.PlayPredicted(args.Sound, ent, ent);
        args.Handled = true;
    }

    private void OnSprintMove(Entity<ReplicatorSprintRevealComponent> ent, ref MoveEvent args)
    {
        if (_timing.ApplyingState || args.NewPosition.EntityId != args.OldPosition.EntityId)
            return;

        if (!TryComp<InputMoverComponent>(ent, out var mover) || !mover.Sprinting || !mover.HasDirectionalMovement)
            return;

        if (!TryComp<InStealthComponent>(ent, out var stealth))
            return;

        var distance = (args.NewPosition.Position - args.OldPosition.Position).Length();
        _stealth.ModifyVisibility(ent, ent.Comp.VisibilityRate * distance, stealth);
    }

    /// <summary>
    /// Drops the replicator's cloak, if it has one.
    /// </summary>
    public void Reveal(EntityUid uid)
    {
        if (TryComp<InStealthComponent>(uid, out var stealth))
            _stealth.SetVisibility(uid, 1f, stealth);
    }
}

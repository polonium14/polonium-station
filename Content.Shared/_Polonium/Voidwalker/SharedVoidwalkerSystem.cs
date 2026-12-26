using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Maps;
using Content.Shared.Movement.Systems;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._Polonium.Voidwalker;

/// <summary>
/// The parts of a voidwalker its client has to predict: walking through glass and moving under the station.
/// </summary>
public abstract partial class SharedVoidwalkerSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movement = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedVoidGlassSystem _glass = default!;
    [Dependency] private TurfSystem _turf = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<VoidwalkerComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<VoidwalkerComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<VoidwalkerComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<VoidwalkerComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<VoidwalkerComponent, InteractionAttemptEvent>(OnInteractionAttempt);
        SubscribeLocalEvent<VoidwalkerComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
    }

    private void OnState(Entity<VoidwalkerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        DivingChanged(ent);
    }

    private void OnPreventCollide(Entity<VoidwalkerComponent> ent, ref PreventCollideEvent args)
    {
        if (!args.Cancelled && !_glass.IsLive(args.OtherEntity) && _glass.IsGlass(args.OtherEntity))
            args.Cancelled = true;
    }

    private void OnRefreshSpeed(Entity<VoidwalkerComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.Diving)
            args.ModifySpeed(ent.Comp.DiveSpeedModifier, ent.Comp.DiveSpeedModifier);
    }

    private void OnAttackAttempt(Entity<VoidwalkerComponent> ent, ref AttackAttemptEvent args)
    {
        if (ent.Comp.Diving)
            args.Cancel();
    }

    private void OnInteractionAttempt(Entity<VoidwalkerComponent> ent, ref InteractionAttemptEvent args)
    {
        if (ent.Comp.Diving)
            args.Cancelled = true;
    }

    private void OnBeforeDamage(Entity<VoidwalkerComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (ent.Comp.Diving && args.Damage.AnyPositive())
            args.Cancelled = true;
    }

    /// <summary>
    /// Open space: no grid at all, or a hole or a lattice on one.
    /// </summary>
    public bool IsInSpace(EntityCoordinates coordinates)
    {
        return !_turf.TryGetTileRef(coordinates, out var tile) || _turf.IsSpace(tile.Value);
    }

    protected void SetDiving(Entity<VoidwalkerComponent> ent, bool diving)
    {
        ent.Comp.Diving = diving;
        Dirty(ent);

        _physics.SetCanCollide(ent, !diving);
        _movement.RefreshMovementSpeedModifiers(ent.Owner);
        DivingChanged(ent);
    }

    protected virtual void DivingChanged(Entity<VoidwalkerComponent> ent)
    {
    }
}

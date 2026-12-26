using Content.Shared._Polonium.Horror.Components;
using Content.Shared._Polonium.Weapons.Melee;
using Content.Shared.ActionBlocker;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Movement.Events;
using Content.Shared.Pulling.Events;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Horror;

/// <summary>
/// A horror on someone's face: it holds on and doesn't move by itself, and the person sees nothing and hits nothing.
/// </summary>
public sealed partial class HorrorFaceSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private BlindableSystem _blindable = default!;
    [Dependency] private BlurryVisionSystem _blurry = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly TimeSpan PopupCooldown = TimeSpan.FromSeconds(2);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EldritchHorrorComponent, UpdateCanMoveEvent>(OnCanMove);
        SubscribeLocalEvent<EldritchHorrorComponent, AttackAttemptEvent>(OnAttack);
        SubscribeLocalEvent<EldritchHorrorComponent, GettingPickedUpAttemptEvent>(OnPickedUp);
        SubscribeLocalEvent<EldritchHorrorComponent, BeingPulledAttemptEvent>(OnPulled);

        SubscribeLocalEvent<HorrorFaceComponent, AfterAutoHandleStateEvent>(OnHandleState);
        SubscribeLocalEvent<HorrorFaceComponent, CanSeeAttemptEvent>(OnCanSee);
        SubscribeLocalEvent<HorrorFaceComponent, GetBlurEvent>(OnGetBlur);
        SubscribeLocalEvent<HorrorFaceComponent, MeleeAimEvent>(OnMeleeAim);
        SubscribeLocalEvent<HorrorFaceComponent, ShotAttemptedEvent>(OnShotAttempted);
        SubscribeLocalEvent<HorrorFaceComponent, ThrowAttemptEvent>(OnThrowAttempt);
    }

    public void SetFace(Entity<EldritchHorrorComponent> ent, EntityUid? face)
    {
        ent.Comp.Face = face;
        Dirty(ent);
        _blocker.UpdateCanMove(ent);
    }

    public void SetLeap(Entity<EldritchHorrorComponent> ent, bool coiled, bool leaping)
    {
        if (ent.Comp.Coiled == coiled && ent.Comp.Leaping == leaping)
            return;

        ent.Comp.Coiled = coiled;
        ent.Comp.Leaping = leaping;
        Dirty(ent);
        _blocker.UpdateCanMove(ent);
    }

    public void Cover(EntityUid person, EntityUid horror, bool blinded)
    {
        var comp = EnsureComp<HorrorFaceComponent>(person);
        comp.Horror = horror;
        comp.Blinded = blinded;
        comp.Blur = 0f;
        Dirty(person, comp);
        RefreshSight(person);
    }

    public void Uncover(Entity<HorrorFaceComponent> ent, float blur, TimeSpan time)
    {
        ent.Comp.Horror = null;
        ent.Comp.Blur = ent.Comp.Blinded ? blur : 0f;
        ent.Comp.BlurEnd = ent.Comp.Blinded ? _timing.CurTime + time : TimeSpan.Zero;
        ent.Comp.Blinded = false;
        Dirty(ent);
        RefreshSight(ent);
    }

    public void Clear(Entity<HorrorFaceComponent> ent)
    {
        ent.Comp.Blur = 0f;
        RefreshSight(ent);
        RemCompDeferred(ent, ent.Comp);
    }

    private void RefreshSight(EntityUid person)
    {
        _blindable.UpdateIsBlind(person);
        _blurry.UpdateBlurMagnitude(person);
    }

    private void OnCanMove(Entity<EldritchHorrorComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.Face != null || ent.Comp.Leaping)
            args.Cancel();
    }

    private void OnAttack(Entity<EldritchHorrorComponent> ent, ref AttackAttemptEvent args)
    {
        if (ent.Comp.Face != null
            || _container.TryGetContainingContainer((ent, null, null), out var container) && container.ID == EldritchHorrorInfestedComponent.HorrorContainerId)
            args.Cancel();
    }

    private void OnPickedUp(Entity<EldritchHorrorComponent> ent, ref GettingPickedUpAttemptEvent args)
    {
        if (ent.Comp.Face != null)
            args.Cancel();
    }

    private void OnPulled(Entity<EldritchHorrorComponent> ent, ref BeingPulledAttemptEvent args)
    {
        if (ent.Comp.Face != null)
            args.Cancel();
    }

    private void OnHandleState(Entity<HorrorFaceComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshSight(ent);
    }

    private void OnCanSee(Entity<HorrorFaceComponent> ent, ref CanSeeAttemptEvent args)
    {
        if (ent.Comp.Blinded)
            args.Cancel();
    }

    private void OnGetBlur(Entity<HorrorFaceComponent> ent, ref GetBlurEvent args)
    {
        args.Blur += ent.Comp.Blur;
    }

    private void OnMeleeAim(Entity<HorrorFaceComponent> ent, ref MeleeAimEvent args)
    {
        args.Miss |= IsBlinded(ent);
    }

    private void OnShotAttempted(Entity<HorrorFaceComponent> ent, ref ShotAttemptedEvent args)
    {
        if (IsBlinded(ent))
            args.Cancel();
    }

    private void OnThrowAttempt(Entity<HorrorFaceComponent> ent, ref ThrowAttemptEvent args)
    {
        if (IsBlinded(ent))
            args.Cancel();
    }

    private bool IsBlinded(Entity<HorrorFaceComponent> ent)
    {
        if (!ent.Comp.Blinded)
            return false;

        if (_timing.CurTime >= ent.Comp.NextWarning)
        {
            ent.Comp.NextWarning = _timing.CurTime + PopupCooldown;
            _popup.PopupEntity(Loc.GetString("horror-face-miss"), ent, ent, PopupType.SmallCaution);
        }

        return true;
    }
}

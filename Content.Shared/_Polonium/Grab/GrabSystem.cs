// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.MartialArts;
using Content.Shared.ActionBlocker;
using Content.Shared.Administration.Logs;
using Content.Shared.Alert;
using Content.Shared.CombatMode;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory.VirtualItem;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Movement.Pulling.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Components;
using Robust.Shared.Timing;

namespace Content.Shared._Polonium.Grab;

/// <summary>
/// Pulling a mob in combat mode holds it: first softly, then firmly, then by the neck.
/// </summary>
public sealed partial class GrabSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private GrabThrownSystem _grabThrown = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MovementSpeedModifierSystem _speed = default!;
    [Dependency] private PullingSystem _pulling = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedCombatModeSystem _combatMode = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedVirtualItemSystem _virtualItem = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    private static readonly SoundSpecifier GrabSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");

    /// <summary>
    /// The most that a difference in mass can help or hinder an escape.
    /// </summary>
    private const float MinMassFactor = 0.5f;
    private const float MaxMassFactor = 2f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GrabbableComponent, GrabAttemptEvent>(OnGrabAttempt);
        SubscribeLocalEvent<GrabbableComponent, GrabReleaseAttemptEvent>(OnReleaseAttempt);
        SubscribeLocalEvent<GrabbableComponent, PullStoppedMessage>(OnGrabbableReleased);
        SubscribeLocalEvent<GrabbableComponent, MoveInputEvent>(OnMoveInput);
        SubscribeLocalEvent<GrabbableComponent, UpdateCanMoveEvent>(OnUpdateCanMove);
        SubscribeLocalEvent<GrabbableComponent, DownedEvent>(OnDowned);
        SubscribeLocalEvent<GrabbableComponent, StoodEvent>(OnStood);
        SubscribeLocalEvent<GrabbableComponent, SpeakAttemptEvent>(OnSpeakAttempt);
        SubscribeLocalEvent<GrabbableComponent, BreathAttemptEvent>(OnBreathAttempt);

        SubscribeLocalEvent<GrabIntentComponent, PullStoppedMessage>(OnPullerReleased);
        SubscribeLocalEvent<GrabIntentComponent, PullHandFreedEvent>(OnPullHandFreed);
        SubscribeLocalEvent<GrabIntentComponent, AttackedEvent>(OnPullerAttacked);
        SubscribeLocalEvent<GrabIntentComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<GrabIntentComponent, BeforeThrowEvent>(OnBeforeThrow);
    }

    private void OnGrabAttempt(Entity<GrabbableComponent> ent, ref GrabAttemptEvent args)
    {
        if (!CanGrab(args.Puller, ent)
            || !TryComp<GrabIntentComponent>(args.Puller, out var intent)
            || !TryComp<MeleeWeaponComponent>(args.Puller, out var melee))
            return;

        args.Handled = true;

        if (_timing.CurTime < melee.NextAttack)
            return;

        melee.NextAttack = _timing.CurTime + intent.StageChangeCooldown;
        DirtyField(args.Puller, melee, nameof(MeleeWeaponComponent.NextAttack));

        if (intent.Stage == GrabStage.Suffocate)
        {
            _stamina.TakeStaminaDamage(ent, intent.SuffocateStaminaDamage, source: args.Puller);
            _audio.PlayPredicted(GrabSound, ent, args.Puller);
        }
        else if (!TrySetStage((args.Puller, intent), ent.AsNullable(), intent.Stage + 1))
        {
            return;
        }

        var combo = new ComboAttackPerformedEvent(ent, args.Puller, ComboAttackType.Grab);
        RaiseLocalEvent(args.Puller, ref combo);
    }

    private bool CanGrab(EntityUid puller, EntityUid target)
    {
        return _combatMode.IsInCombatMode(puller)
               && !HasComp<PacifiedComponent>(puller)
               && HasComp<MobStateComponent>(target)
               && _pulling.GetPuller(target) == puller
               && _blocker.CanInteract(puller, target)
               // Somebody who is held cannot hold others.
               && !_pulling.IsPulled(puller);
    }

    private void OnReleaseAttempt(Entity<GrabbableComponent> ent, ref GrabReleaseAttemptEvent args)
    {
        if (ent.Comp.Stage == GrabStage.No)
            return;

        // The state of a moving mob raises its input again on the client, but the server has already rolled.
        if (_timing.ApplyingState || _timing.CurTime < ent.Comp.NextEscapeAttempt)
        {
            args.Cancelled = true;
            return;
        }

        if (RollEscape(ent, args.Puller))
        {
            _popup.PopupEntity(Loc.GetString("popup-grab-release-success-self"), ent, ent);
            _popup.PopupEntity(
                Loc.GetString("popup-grab-release-success-puller", ("target", Identity.Entity(ent, EntityManager))),
                args.Puller,
                args.Puller,
                PopupType.MediumCaution);
            return;
        }

        args.Cancelled = true;
        ent.Comp.NextEscapeAttempt = _timing.CurTime + ent.Comp.EscapeCooldown;
        Dirty(ent);
        _popup.PopupEntity(Loc.GetString("popup-grab-release-fail-self"), ent, ent, PopupType.SmallCaution);
    }

    private void OnGrabbableReleased(Entity<GrabbableComponent> ent, ref PullStoppedMessage args)
    {
        if (args.PulledUid != ent.Owner
            || ent.Comp.Stage == GrabStage.No && ent.Comp.NextEscapeAttempt == TimeSpan.Zero)
            return;

        ent.Comp.Stage = GrabStage.No;
        // The next grab is a new one, a failed escape from this one does not count there.
        ent.Comp.NextEscapeAttempt = TimeSpan.Zero;
        Dirty(ent);
        _blocker.UpdateCanMove(ent);
    }

    private void OnMoveInput(Entity<GrabbableComponent> ent, ref MoveInputEvent args)
    {
        // Walking away is enough for a soft hold, the firmer ones have to be fought off.
        if (ent.Comp.Stage == GrabStage.Soft
            && args.HasDirectionalMovement
            && _blocker.CanInteract(ent, null)
            && TryComp<PullableComponent>(ent, out var pullable))
            _pulling.TryStopPull(ent, pullable, ent);
    }

    private void OnUpdateCanMove(Entity<GrabbableComponent> ent, ref UpdateCanMoveEvent args)
    {
        // Only those who can move can get up, and a soft hold does not pin anybody to the ground.
        if (ent.Comp.Stage >= GrabStage.Hard || ent.Comp.Stage == GrabStage.Soft && !_standing.IsDown(ent.Owner))
            args.Cancel();
    }

    private void OnDowned(Entity<GrabbableComponent> ent, ref DownedEvent args)
    {
        if (ent.Comp.Stage != GrabStage.No)
            _blocker.UpdateCanMove(ent);
    }

    private void OnStood(Entity<GrabbableComponent> ent, ref StoodEvent args)
    {
        if (ent.Comp.Stage != GrabStage.No)
            _blocker.UpdateCanMove(ent);
    }

    /// <summary>
    /// Whether a mob that is pulled can try to break free now, or still has to wait after the last failure.
    /// </summary>
    public bool CanTryEscape(Entity<GrabbableComponent?> ent)
    {
        return !Resolve(ent, ref ent.Comp, false)
               || ent.Comp.Stage == GrabStage.No
               || _timing.CurTime >= ent.Comp.NextEscapeAttempt;
    }

    private void OnSpeakAttempt(Entity<GrabbableComponent> ent, ref SpeakAttemptEvent args)
    {
        if (ent.Comp.Stage != GrabStage.Suffocate)
            return;

        _popup.PopupEntity(Loc.GetString("popup-grabbed-cant-speak"), ent, ent, PopupType.MediumCaution);
        args.Cancel();
    }

    private void OnBreathAttempt(Entity<GrabbableComponent> ent, ref BreathAttemptEvent args)
    {
        args.Cancelled |= ent.Comp.Stage == GrabStage.Suffocate;
    }

    private void OnPullerReleased(Entity<GrabIntentComponent> ent, ref PullStoppedMessage args)
    {
        if (args.PullerUid != ent.Owner || ent.Comp.Stage == GrabStage.No)
            return;

        ent.Comp.Stage = GrabStage.No;
        Dirty(ent);
        _virtualItem.DeleteInHandsMatching(ent, args.PulledUid);
        _speed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    /// <summary>
    /// Somebody who fights back can loosen the hold.
    /// </summary>
    private void OnPullerAttacked(Entity<GrabIntentComponent> ent, ref AttackedEvent args)
    {
        if (ent.Comp.Stage == GrabStage.No
            || _pulling.GetPulling(ent) != args.User
            || !TryComp<GrabbableComponent>(args.User, out var grabbable)
            || !RollEscape((args.User, grabbable), ent))
            return;

        TrySetStage(ent.AsNullable(), (args.User, grabbable), ent.Comp.Stage - 1);
    }

    private void OnRefreshSpeed(Entity<GrabIntentComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (ent.Comp.SpeedModifiers.TryGetValue(ent.Comp.Stage, out var modifier))
            args.ModifySpeed(modifier, modifier);
    }

    /// <summary>
    /// Throwing the hand that holds somebody throws them.
    /// </summary>
    private void OnBeforeThrow(Entity<GrabIntentComponent> ent, ref BeforeThrowEvent args)
    {
        if (args.Cancelled
            || ent.Comp.Stage < GrabStage.Hard
            || !_combatMode.IsInCombatMode(ent)
            || !TryComp<VirtualItemComponent>(args.ItemUid, out var hand)
            || _pulling.GetPulling(ent) is not { } target
            || hand.BlockingEntity != target
            || !TryComp<PullableComponent>(target, out var pullable))
            return;

        args.Cancelled = true;

        var direction = args.Direction;
        if (direction.Length() > ent.Comp.ThrowDistance)
            direction = direction.Normalized() * ent.Comp.ThrowDistance;

        _pulling.TryStopPull(target, pullable, ent);
        _grabThrown.Throw(target, ent, direction, ent.Comp.ThrowSpeed, new(ent.Comp.ThrowDamage));
        _audio.PlayPvs(GrabSound, target);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):user} threw {ToPrettyString(target):target}");
    }

    /// <summary>
    /// Changes how firmly the puller holds the target. Fails if the puller lacks a free hand.
    /// </summary>
    public bool TrySetStage(Entity<GrabIntentComponent?> puller, Entity<GrabbableComponent?> target, GrabStage stage)
    {
        if (!Resolve(puller, ref puller.Comp, false)
            || !Resolve(target, ref target.Comp, false)
            || _pulling.GetPulling(puller) != target.Owner)
            return false;

        if (!TryTakeHands(puller, target, stage))
        {
            _popup.PopupEntity(Loc.GetString("popup-grab-need-hand"), puller, puller);
            return false;
        }

        puller.Comp.Stage = stage;
        target.Comp.Stage = stage;
        Dirty(puller);
        Dirty(target);
        FreeHands(puller, target, stage);

        if (TryComp<PullerComponent>(puller, out var pullerComp))
            _alerts.ShowAlert(puller.Owner, pullerComp.PullingAlert, (short) stage);
        if (TryComp<PullableComponent>(target, out var pullableComp))
            _alerts.ShowAlert(target.Owner, pullableComp.PulledAlert, (short) stage);

        _blocker.UpdateCanMove(target);
        _speed.RefreshMovementSpeedModifiers(puller.Owner);

        ShowStage(puller, target, stage);
        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(puller):user} changed the grab on {ToPrettyString(target):target} to {stage}");
        return true;
    }

    private void ShowStage(EntityUid puller, EntityUid target, GrabStage stage)
    {
        _audio.PlayPredicted(GrabSound, target, puller);

        var pullerName = Identity.Entity(puller, EntityManager);
        var targetName = Identity.Entity(target, EntityManager);
        var (self, others, victim) = stage switch
        {
            GrabStage.Soft => ("popup-grab-soft-self", "popup-grab-soft-others", "popup-grab-soft-target"),
            GrabStage.Hard => ("popup-grab-hard-self", "popup-grab-hard-others", "popup-grab-hard-target"),
            GrabStage.Suffocate => ("popup-grab-suffocate-self", "popup-grab-suffocate-others", "popup-grab-suffocate-target"),
            _ => ("popup-grab-no-self", "popup-grab-no-others", "popup-grab-no-target"),
        };

        _popup.PopupEntity(Loc.GetString(self, ("target", targetName)),
            Loc.GetString(others, ("puller", pullerName), ("target", targetName)),
            puller,
            puller);

        var type = stage switch
        {
            GrabStage.Hard => PopupType.MediumCaution,
            GrabStage.Suffocate => PopupType.LargeCaution,
            _ => PopupType.Small,
        };
        _popup.PopupEntity(Loc.GetString(victim, ("puller", pullerName)), target, target, type);
    }

    /// <summary>
    /// Loosening a grab frees a hand, and that must not end the pull
    /// while the puller still holds the target with as many hands as the grab takes.
    /// </summary>
    private void OnPullHandFreed(Entity<GrabIntentComponent> ent, ref PullHandFreedEvent args)
    {
        var needed = GetNeededHands(ent, ent.Comp.Stage);
        // Those who pull without hands keep pulling after the grab ends.
        // The client replaces its predicted hands with the real ones here, only the server can end the pull.
        args.KeepPull |= ent.Comp.Stage == GrabStage.No
            ? needed == 0
            : _timing.ApplyingState || GetHoldingHands(ent, args.Pulled).Count >= needed;
    }

    /// <summary>
    /// Choking takes one hand more than pulling, and those who pull without hands need one to hold somebody.
    /// </summary>
    private int GetNeededHands(EntityUid puller, GrabStage stage)
    {
        return stage switch
        {
            GrabStage.Suffocate => 2,
            GrabStage.No when TryComp<PullerComponent>(puller, out var comp) && !comp.NeedsHands => 0,
            _ => 1,
        };
    }

    private List<Entity<VirtualItemComponent>> GetHoldingHands(EntityUid puller, EntityUid target)
    {
        var hands = new List<Entity<VirtualItemComponent>>();
        foreach (var item in _hands.EnumerateHeld(puller))
        {
            if (TryComp<VirtualItemComponent>(item, out var hand) && hand.BlockingEntity == target)
                hands.Add((item, hand));
        }

        return hands;
    }

    private bool TryTakeHands(EntityUid puller, EntityUid target, GrabStage stage)
    {
        for (var i = GetHoldingHands(puller, target).Count; i < GetNeededHands(puller, stage); i++)
        {
            if (!_virtualItem.TrySpawnVirtualItemInHand(target, puller))
                return false;
        }

        return true;
    }

    private void FreeHands(EntityUid puller, EntityUid target, GrabStage stage)
    {
        foreach (var hand in GetHoldingHands(puller, target).Skip(GetNeededHands(puller, stage)))
        {
            _virtualItem.DeleteVirtualItem(hand, puller);
        }
    }

    private bool RollEscape(Entity<GrabbableComponent> target, EntityUid puller)
    {
        if (!TryComp<GrabIntentComponent>(puller, out var intent)
            || !intent.EscapeChances.TryGetValue(target.Comp.Stage, out var chance))
            return true;

        if (TryComp<PhysicsComponent>(target, out var targetBody)
            && TryComp<PhysicsComponent>(puller, out var pullerBody)
            && pullerBody.Mass > 0f)
            chance *= Math.Clamp(targetBody.Mass / pullerBody.Mass * MaxMassFactor, MinMassFactor, MaxMassFactor);

        if (_standing.IsDown(target.Owner))
            chance *= intent.DownedEscapeMultiplier;

        return SharedRandomExtensions.PredictedProb(_timing,
            Math.Clamp(chance, 0f, 1f),
            GetNetEntity(target),
            GetNetEntity(puller));
    }
}

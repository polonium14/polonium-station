// Ported from Goob Station (https://github.com/Goob-Station/Goob-Station), reworked for Polonium.
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._Polonium.Grab;
using Content.Shared._Polonium.MartialArts;
using Content.Shared.Chat;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Events;
using Content.Shared.Eye.Blinding.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Standing;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.MartialArts;

public sealed partial class MartialArtsSystem
{
    private static readonly EntProtoId SlowdownEffect = "MartialArtsSlowdownStatusEffect";
    private static readonly EntProtoId SleepEffect = "StatusEffectForcedSleeping";

    private static readonly SoundSpecifier LightHit = new SoundPathSpecifier("/Audio/Weapons/genhit1.ogg");
    private static readonly SoundSpecifier KickHit = new SoundPathSpecifier("/Audio/Weapons/genhit2.ogg");
    private static readonly SoundSpecifier HeavyHit = new SoundPathSpecifier("/Audio/Weapons/genhit3.ogg");

    private static readonly TimeSpan KickSleepTime = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan EyePokeTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan DiscombobulateTime = TimeSpan.FromSeconds(5);

    private const float DiscombobulateSpeed = 0.5f;
    private const float WheelThrowSpeed = 5f;

    /// <summary>
    /// Damage that every consecutive bite adds to the next one.
    /// </summary>
    private const float ConsecutiveBiteDamage = 5f;

    /// <summary>
    /// How much less stamina the knee costs somebody who is already lying down.
    /// </summary>
    private const float DownedKneeStaminaReduction = 20f;

    private void InitializeMoves()
    {
        SubscribeLocalEvent<ArmbarredComponent, StoodEvent>(OnArmbarredStood);
        SubscribeLocalEvent<ArmbarredComponent, PullStoppedMessage>(OnArmbarReleased);
    }

    /// <summary>
    /// Performs the move of a combo if the target is in the right position.
    /// </summary>
    private bool TryPerform(Entity<MartialArtsKnowledgeComponent> ent, EntityUid target, MartialArtComboPrototype combo, MartialArtPrototype style)
    {
        var downed = Standing.IsDown(target);
        switch (combo.Move)
        {
            case ComboMove.CqcSlam:
                if (downed)
                    return false;

                Hurt(ent, target, combo.DamageType, combo.Damage);
                KnockDown(target, combo.KnockdownTime, combo);
                StopPull(target, ent);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.CqcKick:
                if (downed)
                {
                    if (TryComp<StaminaComponent>(target, out var stamina) && stamina.Critical)
                        _status.TryAddStatusEffectDuration(target, SleepEffect, KickSleepTime);

                    Hurt(ent, target, combo.DamageType, combo.Damage);
                    _stamina.TakeStaminaDamage(target, combo.StaminaDamage * 2 + 5, source: ent);
                }
                else
                {
                    _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                }

                ThrowAway(ent, target, combo);
                Audio.PlayPvs(KickHit, target);
                return true;

            case ComboMove.CqcRestrain:
                KnockDown(target, combo.KnockdownTime, combo);
                _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                return true;

            case ComboMove.CqcPressure:
                // An exhausted target drops everything, so the item goes first.
                StealActiveItem(ent, target);
                _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                return true;

            case ComboMove.CqcConsecutive:
                Hurt(ent, target, combo.DamageType, combo.Damage);
                _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                Audio.PlayPvs(LightHit, target);
                return true;

            case ComboMove.JudoDiscombobulate:
                _movementMod.TryUpdateMovementSpeedModDuration(target, SlowdownEffect, DiscombobulateTime, DiscombobulateSpeed);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.JudoEyePoke:
                _status.TryAddStatusEffectDuration(target, BlindnessSystem.BlindingStatusEffect, EyePokeTime);
                Hurt(ent, target, combo.DamageType, combo.Damage);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.JudoThrow:
                if (downed)
                    return false;

                KnockDown(target, combo.KnockdownTime * GetStaminaVulnerability(target), combo);
                _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                StopPull(target, ent);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.JudoArmbar:
                return downed && TryArmbar(ent, target, combo);

            case ComboMove.JudoWheelThrow:
                if (!downed || !TryComp<ArmbarredComponent>(target, out var armbar) || armbar.Puller != ent.Owner)
                    return false;

                _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                StopPull(target, ent);
                // Over the shoulder, so the target lands behind the attacker.
                _grabThrown.Throw(target,
                    ent,
                    _transform.GetWorldPosition(ent) - _transform.GetWorldPosition(target),
                    WheelThrowSpeed);
                GetUp(ent);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.CarpGnashingTeeth:
                Hurt(ent, target, combo.DamageType, combo.Damage + ent.Comp.ConsecutiveBites * ConsecutiveBiteDamage);
                ent.Comp.ConsecutiveBites++;
                Audio.PlayPvs(LightHit, target);
                Shout(ent, downed ? style.SayingsDowned : style.Sayings);
                return true;

            case ComboMove.CarpKneeHaul:
                if (downed)
                {
                    Hurt(ent, target, combo.DamageType, combo.Damage / 2);
                    _stamina.TakeStaminaDamage(target, combo.StaminaDamage - DownedKneeStaminaReduction, source: ent);
                    _hands.TryDrop(target);
                }
                else
                {
                    Hurt(ent, target, combo.DamageType, combo.Damage);
                    _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: ent);
                    KnockDown(target, combo.KnockdownTime, combo);
                }

                StopPull(target, ent);
                Audio.PlayPvs(HeavyHit, target);
                return true;

            case ComboMove.CarpCrashingWaves:
                if (downed || IsHeldByOther(target, ent))
                    return false;

                ThrowAway(ent, target, combo);
                Audio.PlayPvs(KickHit, target);
                return true;

            default:
                Log.Error($"The combo {combo.ID} has an unknown move {combo.Move}");
                return false;
        }
    }

    private void KnockDown(EntityUid target, TimeSpan time, MartialArtComboPrototype combo)
    {
        _stun.TryKnockdown(target, time, drop: combo.DropItems);
    }

    private void ThrowAway(EntityUid user, EntityUid target, MartialArtComboPrototype combo)
    {
        // Whoever else holds the target keeps it in place.
        if (IsHeldByOther(target, user))
            return;

        StopPull(target, user);

        var direction = _transform.GetWorldPosition(target) - _transform.GetWorldPosition(user);
        if (direction.LengthSquared() > 0f)
            _grabThrown.Throw(target, user, direction.Normalized(), combo.ThrowSpeed, dropItems: combo.DropItems);
    }

    private void StealActiveItem(EntityUid user, EntityUid target)
    {
        if (!_hands.TryGetActiveItem(target, out var item)
            || !_hands.TryDrop(target, item.Value)
            || !_hands.TryGetEmptyHand(user, out var hand)
            || !_hands.TryPickup(user, item.Value, hand))
            return;

        _hands.SetActiveHand(user, hand);
    }

    /// <summary>
    /// Armor and drugs that change stamina damage change the knockdown the same way.
    /// </summary>
    private float GetStaminaVulnerability(EntityUid target)
    {
        var ev = new BeforeStaminaDamageEvent(1f);
        RaiseLocalEvent(target, ref ev);
        return ev.Cancelled ? 0f : ev.Value;
    }

    private bool TryArmbar(EntityUid user, EntityUid target, MartialArtComboPrototype combo)
    {
        if (!TryComp<GrabIntentComponent>(user, out var grab)
            || _pulling.GetPulling(user) != target
            || grab.Stage != GrabStage.Suffocate && !_grab.TrySetStage((user, grab), target, GrabStage.Suffocate))
            return false;

        if (!HasComp<ArmbarredComponent>(target))
        {
            _stamina.TakeStaminaDamage(target, combo.StaminaDamage, source: user);
            AddComp<ArmbarredComponent>(target).Puller = user;
        }

        KnockDown(target, combo.KnockdownTime * GetStaminaVulnerability(target), combo);
        Audio.PlayPvs(HeavyHit, target);
        return true;
    }

    private void OnArmbarredStood(Entity<ArmbarredComponent> ent, ref StoodEvent args)
    {
        StopPull(ent, ent.Comp.Puller);
        RemCompDeferred<ArmbarredComponent>(ent);
    }

    private void OnArmbarReleased(Entity<ArmbarredComponent> ent, ref PullStoppedMessage args)
    {
        if (args.PulledUid == ent.Owner)
            RemCompDeferred<ArmbarredComponent>(ent);
    }

    private void Shout(EntityUid user, List<LocId> sayings)
    {
        if (sayings.Count > 0)
            _chat.TrySendInGameICMessage(user, Loc.GetString(_random.Pick(sayings)), InGameICChatType.Speak, false);
    }
}

// SPDX-FileCopyrightText: 2026 Nikita (Nick) <174215049+nikitosych@users.noreply.github.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

// SPDX-FileCopyrightText: 2025 August Eymann <august.eymann@gmail.com>
// SPDX-FileCopyrightText: 2025 GoobBot <uristmchands@proton.me>
// // SPDX-FileCopyrightText: 2025 gluesniffler <linebarrelerenthusiast@gmail.com>
// SPDX-FileCopyrightText: 2025 Polonium Space <admin@ss14.pl>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Alert;
using Content.Shared.Bed.Sleep;
using Content.Shared.Buckle.Components;
using Content.Shared.CCVar;
using Content.Shared.Cuffs.Components;
using Content.Shared._Shitmed.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Gravity;
using Content.Shared.Humanoid;
using Content.Shared.Input;
using Content.Shared.Jittering;
using Content.Shared.Mech.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Rounding;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Vehicle.Components;
using Content.Shared.Zombies;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using System.Numerics;

namespace Content.Shared.Movement.Sprinting;

public abstract partial class SharedSprintingSystem : EntitySystem
{
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;
    [Dependency] private SharedPopupSystem _popupSystem = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedMoverController _moverController = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private SharedJitteringSystem _jittering = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!; // Polonium: sprinting spends stamina

    public TimeSpan SprintsDelay { get; private set; }

    public override void Initialize()
    {
        SubscribeLocalEvent<SprinterComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<SprinterComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<SprinterComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        CommandBinds.Builder
            .Bind(ContentKeyFunctions.Sprint, new SprintInputCmdHandler(this))
            .Register<SharedSprintingSystem>();
        SubscribeLocalEvent<SprinterComponent, SprintToggleEvent>(OnSprintToggle);
        SubscribeLocalEvent<SprinterComponent, MobStateChangedEvent>(OnMobStateChangedEvent);
        SubscribeLocalEvent<SprinterComponent, SleepStateChangedEvent>(OnSleep);
        SubscribeLocalEvent<SprinterComponent, ToggleWalkEvent>(OnToggleWalk);
        SubscribeLocalEvent<SprinterComponent, KnockedDownEvent>(OnSprintDisablingEvent);
        SubscribeLocalEvent<SprinterComponent, StunnedEvent>(OnSprintDisablingEvent);
        SubscribeLocalEvent<SprinterComponent, DownedEvent>(OnDowned);
        SubscribeLocalEvent<CuffableComponent, SprintAttemptEvent>(OnCuffableSprintAttempt);
        SubscribeLocalEvent<StandingStateComponent, SprintAttemptEvent>(OnStandingStateSprintAttempt);
        SubscribeLocalEvent<SprinterComponent, EntityZombifiedEvent>(OnZombified);
        SubscribeLocalEvent<BuckleComponent, SprintAttemptEvent>(OnBuckleSprintAttempt);
        SubscribeLocalEvent<VehicleOperatorComponent, SprintAttemptEvent>(OnMechPilotSprintAttempt);
        SubscribeLocalEvent<SlowedDownComponent, RefreshMovementSpeedModifiersEvent>(OnSlowedDownRefresh);

        SprintsDelay = TimeSpan.FromSeconds(_cfg.GetCVar(CCVars.SecondsBetweenSprints));
        _cfg.OnValueChanged(CCVars.SecondsBetweenSprints, OnSprintsDelayChanged, true);
    }

    private void OnSprintsDelayChanged(float value)
    {
        SprintsDelay = TimeSpan.FromSeconds(value);
    }

    #region Core Functions

    private sealed class SprintInputCmdHandler(SharedSprintingSystem system) : InputCmdHandler
    {
        public override bool HandleCmdMessage(IEntityManager entManager, ICommonSession? session, IFullInputCmdMessage message)
        {
            if (session?.AttachedEntity == null)
                return false;

            system.HandleSprintInput(session, message);
            return false;
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // We dont add it to the EQE since the comp might get added as this runs.
        var query = EntityQueryEnumerator<SprinterComponent>();
        var curTime = _timing.CurTime;
        while (query.MoveNext(out var uid, out var comp))
        {
            if (curTime < comp.NextUpdate)
                continue;

            comp.NextUpdate = curTime + comp.UpdateRate;

            // Polonium: a body with stamina sprints on its stamina, which recovers on its own
            if (TryComp<StaminaComponent>(uid, out var stamina))
            {
                if (comp.StaminaExhausted)
                    UpdateExhaustion((uid, comp), stamina);

                if (comp.IsSprinting && SpendStamina((uid, comp), stamina))
                    continue;
            }
            // Polonium end

            float delta;
            if (comp.IsSprinting)
            {
                delta = comp.SprintCapacityDrainRate * comp.SprintCapacityDrainMultiplier;
            }
            else if (
                curTime > comp.LastDepleted + TimeSpan.FromSeconds(comp.DelaySecondsAfterDeplete)
                )
            {
                delta = -(comp.SprintCapacityRegenRate * comp.SprintCapacityRegenMultiplier);
            }
            else
            {
                continue;
            }

            ModifySprintCapacity(uid, comp, delta);
        }
    }

    private void OnStartup(Entity<SprinterComponent> ent, ref ComponentStartup args)
    {
        ent.Comp.CurrentSprintCapacity = ent.Comp.SprintCapacity;
        RefreshAlert(ent, ent.Comp);
    }

    private void OnShutdown(Entity<SprinterComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.IsSprinting)
            ToggleSprint(ent, ent.Comp, false);

        _alerts.ClearAlert(ent.Owner, ent.Comp.SprintAlert);
        _cfg.UnsubValueChanged(CCVars.SecondsBetweenSprints, OnSprintsDelayChanged);
    }

    private void OnRefreshSpeed(Entity<SprinterComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!ent.Comp.IsSprinting)
            return;

        args.ModifySpeed(ent.Comp.SprintSpeedMultiplier);
    }

    private void HandleSprintInput(ICommonSession? session, IFullInputCmdMessage message)
    {
        if (session?.AttachedEntity == null
            || !TryComp<SprinterComponent>(session.AttachedEntity, out var sprinterComponent)
            || !TryComp<InputMoverComponent>(session.AttachedEntity, out var inputMoverComponent)
            || !sprinterComponent.IsSprinting
            // We check this instead of physics so that we can gatekeep sprinting to only work when you are moving intentionally, and not walking.
            && _moverController.GetVelocityInput(inputMoverComponent).Sprinting == Vector2.Zero)
            return;

        if (!sprinterComponent.CanSprint)
        {
            if (message.State == BoundKeyState.Down) // Without this check the message triggers when holding and releasing.
                _popupSystem.PopupClient(Loc.GetString("sprint-disabled"), session.AttachedEntity.Value, session.AttachedEntity.Value, PopupType.Medium);
            return;
        }

        RaiseLocalEvent(session.AttachedEntity.Value, new SprintToggleEvent(!sprinterComponent.IsSprinting && message.State == BoundKeyState.Down));
    }

    private void ModifySprintCapacity(EntityUid uid, SprinterComponent comp, float delta)
    {
        var newValue = comp.CurrentSprintCapacity - delta;
        var clamped = Math.Clamp(newValue, 0f, comp.SprintCapacity);

        if (MathHelper.CloseTo(clamped, comp.CurrentSprintCapacity))
            return;

        comp.CurrentSprintCapacity = clamped;

        if (clamped <= 0f)
        {
            StopSprinting(uid, comp, depleted: true);
        }
        else if (clamped >= comp.SprintThreshold)
        {
            ApplySlowdown(uid, recover: true);
        }

        RefreshAlert(uid, comp);
        Dirty(uid, comp);
    }


    private void OnSprintToggle(EntityUid uid, SprinterComponent component, ref SprintToggleEvent args) =>
        ToggleSprint(uid, component, args.IsSprinting);

    private void ToggleSprint(EntityUid uid, SprinterComponent component, bool newSprintState, bool gracefulStop = true)
    {
        // Breaking these into two separate if's for better readability
        if (newSprintState == component.IsSprinting)
            return;

        if (newSprintState
            && (!CanSprint(uid, component, showPopup: true)
            || _timing.CurTime - component.LastSprint < SprintsDelay))
            return;

        component.LastSprint = _timing.CurTime;
        component.IsSprinting = newSprintState;

        if (newSprintState)
        {
            RaiseLocalEvent(uid, new SprintStartEvent());
            _audio.PlayPredicted(component.SprintStartupSound, uid, uid);
        }

        if (!gracefulStop)
        {
            _damageable.TryChangeDamage(uid, component.SprintDamageSpecifier);
            var randomDamage = _random.NextFloat(component.SprintDamageMin, component.SprintDamageMax);
            // Polonium: an abrupt stop costs stamina, still never past the first slowdown
            if (TryComp<StaminaComponent>(uid, out var stamina))
            {
                var limit = SprintStaminaLimit(stamina);
                var cost = MathF.Min(randomDamage * limit, limit - stamina.StaminaDamage);
                if (cost > 0f)
                    _stamina.TakeStaminaDamage(uid, cost, stamina, visual: false, ignoreResist: true, log: false);
            }
            else
                ModifySprintCapacity(uid, component, randomDamage);
            // Polonium end
        }

        _movementSpeed.RefreshMovementSpeedModifiers(uid);
        Dirty(uid, component);
    }

    private void StopSprinting(EntityUid uid, SprinterComponent? sprintComp, bool depleted = false)
    {
        if (!Resolve(uid, ref sprintComp))
            return;

        ToggleSprint(uid, sprintComp, false);

        if (depleted)
        {
            var sex = CompOrNull<HumanoidProfileComponent>(uid)?.Sex ?? Sex.Unsexed;


            var audioParams = AudioParams.Default.WithVariation(0.1f).AddVolume(-3f);
            var playback = _audio.PlayPredicted(sprintComp.ExhaustedSounds[sex], uid, uid, audioParams);

            // Polonium: stamina at its first threshold already slows the runner down; the sprint's own
            // slowdown takes over once the stamina drops below it, see UpdateExhaustion
            if (HasComp<StaminaComponent>(uid))
            {
                sprintComp.StaminaExhausted = true;
                Dirty(uid, sprintComp);
            }
            else
                ApplySlowdown(uid);
            RaiseLocalEvent(uid, new SprintCapacityDepletedEvent());

            _jittering.DoJitter(uid, TimeSpan.FromSeconds(4f), false, 3f, 6f);

            Dirty(uid, sprintComp);
        }
    }

    private void ApplySlowdown(Entity<SprinterComponent?> ent, bool recover = false)
    {
        if (!Resolve(ent, ref ent.Comp))
            return;

        if (recover)
        {
            RemComp<SlowedDownComponent>(ent);
            RaiseLocalEvent(ent, new SprintCapacityRecoveredEvent());

            return;
        }

        EnsureComp<SlowedDownComponent>(ent, out var comp);

        comp.WalkSpeedModifier = comp.SprintSpeedModifier = ent.Comp.DepletedSpeedModifier;

        ent.Comp.LastDepleted = _timing.CurTime;

        _movementSpeed.RefreshMovementSpeedModifiers(ent.Owner);
    }

    private void RefreshAlert(EntityUid uid, SprinterComponent? comp)
    {
        if (!Resolve(uid, ref comp))
            return;

        // Don't show the sprint alert if the entity currently cannot sprint. This avoids
        // presenting a useless sprint bar for entities that are restrained, lying down, etc.
        // Polonium: a body with stamina has one bar, the stamina one
        if (!CanSprint(uid, comp) || !comp.CanSprint || HasComp<StaminaComponent>(uid))
        {
            _alerts.ClearAlert(uid, comp.SprintAlert);
            return;
        }

        var level = ContentHelpers.RoundToLevels(
            MathF.Max(0f, comp.SprintCapacity - comp.CurrentSprintCapacity),
            comp.SprintCapacity,
            8);

        _alerts.ShowAlert(uid, comp.SprintAlert, (short)level);
    }

    // Polonium: sprinting spends stamina
    /// <summary>
    /// Pays for a tick of sprinting with stamina. False when the stamina refused the damage (godmode, protection),
    /// so the sprint capacity pays instead and the sprint still ends.
    /// </summary>
    private bool SpendStamina(Entity<SprinterComponent> ent, StaminaComponent stamina)
    {
        var limit = SprintStaminaLimit(stamina);
        var cost = MathF.Min(ent.Comp.SprintStaminaPerSecond * (float) ent.Comp.UpdateRate.TotalSeconds, limit - stamina.StaminaDamage);
        if (cost > 0f)
        {
            var before = stamina.StaminaDamage;
            _stamina.TakeStaminaDamage(ent, cost, stamina, visual: false, ignoreResist: true, log: false);
            if (stamina.StaminaDamage <= before)
                return false;
        }

        if (stamina.StaminaDamage >= limit)
            StopSprinting(ent, ent.Comp, depleted: true);
        return true;
    }

    /// <summary>
    /// Keeps a runner who ran out of stamina slowed until it may sprint again, like the old sprint
    /// capacity did. The slowdown starts only once the stamina's own first slowdown has passed,
    /// so the two never stack.
    /// </summary>
    private void UpdateExhaustion(Entity<SprinterComponent> ent, StaminaComponent stamina)
    {
        var limit = SprintStaminaLimit(stamina);
        if (stamina.StaminaDamage <= limit * (1f - ent.Comp.SprintThreshold))
        {
            ent.Comp.StaminaExhausted = false;
            Dirty(ent);
            if (HasComp<SlowedDownComponent>(ent))
                ApplySlowdown(ent.Owner, recover: true);
        }
        else if (stamina.StaminaDamage < limit - 0.01f && !HasComp<SlowedDownComponent>(ent))
        {
            ApplySlowdown(ent.Owner);
        }
    }

    /// <summary>
    /// Stamina damage just past the first slowdown threshold: as far as sprinting can tire a body.
    /// A hair over, so float rounding never leaves the runner short of the slowdown.
    /// </summary>
    private static float SprintStaminaLimit(StaminaComponent stamina)
    {
        var first = 1f;
        foreach (var (threshold, _) in stamina.StunModifierThresholds)
        {
            if (threshold > 0 && threshold.Float() < first)
                first = threshold.Float();
        }

        return stamina.CritThreshold * first + 0.01f;
    }
    // Polonium end

    #endregion

    #region Conditionals

    private bool CanSprint(EntityUid uid, SprinterComponent component, bool showPopup = false)
    {
        if (MathF.Max(0f, component.CurrentSprintCapacity) <= 0f)
            return false;

        // Polonium: a sprint needs some stamina left below the first slowdown
        if (TryComp<StaminaComponent>(uid, out var stamina)
            && stamina.StaminaDamage > SprintStaminaLimit(stamina) * (1f - component.SprintThreshold))
        {
            if (showPopup)
                _popupSystem.PopupEntity(Loc.GetString("sprint-too-tired"), uid, uid, PopupType.Medium);
            return false;
        }
        // Polonium end

        // Awaiting on a wizden PR that refactors gravity from whatever the fuck this is.
        if (_gravity.IsWeightless(uid))
        {
            if (showPopup)
                _popupSystem.PopupClient(Loc.GetString("no-sprint-while-weightless"), uid, uid, PopupType.Medium);
            return false;
        }

        var ev = new SprintAttemptEvent { ShowPopup = showPopup };
        RaiseLocalEvent(uid, ref ev);

        return !ev.Cancelled;
    }

    private void OnCuffableSprintAttempt(EntityUid uid, CuffableComponent component, ref SprintAttemptEvent args)
    {
        if (component.CanStillInteract)
            return;

        if (args.ShowPopup)
            _popupSystem.PopupClient(Loc.GetString("no-sprint-while-restrained"), uid, uid, PopupType.Medium);
        args.Cancel();
    }

    private void OnStandingStateSprintAttempt(EntityUid uid, StandingStateComponent component, ref SprintAttemptEvent args)
    {
        if (!_standing.IsDown((uid, component)))
            return;

        if (args.ShowPopup)
            _popupSystem.PopupClient(Loc.GetString("no-sprint-while-lying"), uid, uid, PopupType.Medium);
        args.Cancel();
    }

    #endregion

    #region Misc.Handlers
    private void OnMobStateChangedEvent(EntityUid uid, SprinterComponent component, MobStateChangedEvent args)
    {
        if (!component.IsSprinting)
            return;

        if (args.NewMobState is not (MobState.Critical or MobState.Dead))
            return;

        ToggleSprint(args.Target, component, false);
    }

    private void OnSleep(EntityUid uid, SprinterComponent component, ref SleepStateChangedEvent args)
    {
        if (!component.IsSprinting
            || !args.FellAsleep)
            return;

        ToggleSprint(uid, component, false, gracefulStop: false);
    }

    private void OnToggleWalk(EntityUid uid, SprinterComponent component, ref ToggleWalkEvent args)
    {
        if (!component.IsSprinting)
            return;

        ToggleSprint(uid, component, false);
    }

    private void OnSprintDisablingEvent<T>(EntityUid uid, SprinterComponent component, ref T args) where T : notnull
    {
        if (!component.IsSprinting)
            return;

        ToggleSprint(uid, component, false, gracefulStop: false);
    }

    // Down() is also used by leg-collapse trauma. Abrupt-stop blunt there cracked legs further
    // and locked players into a stand→refresh→fall loop. KnockedDown/Stunned still punish hard.
    private void OnDowned(EntityUid uid, SprinterComponent component, ref DownedEvent args)
    {
        if (!component.IsSprinting)
            return;

        ToggleSprint(uid, component, false);
    }
    private void OnZombified(EntityUid uid, SprinterComponent component, ref EntityZombifiedEvent args) =>
        component.SprintSpeedMultiplier *= 0.9f; // We dont want super fast zombies do we?

    private void OnBuckleSprintAttempt(EntityUid uid, BuckleComponent component, ref SprintAttemptEvent args)
    {
        if (component.BuckledTo == null
            || !TryComp<SprinterComponent>(component.BuckledTo, out var sprinterComponent)
            || sprinterComponent.IsSprinting)
            return;

        args.Cancel();
    }

    private void OnMechPilotSprintAttempt(EntityUid uid, VehicleOperatorComponent component, ref SprintAttemptEvent args)
    {
        if (component.Vehicle is not { } vehicle
            || !TryComp<SprinterComponent>(vehicle, out var sprinterComponent)
            || sprinterComponent.IsSprinting)
            return;

        args.Cancel();
    }

    private void OnSlowedDownRefresh(Entity<SlowedDownComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        args.ModifySpeed(ent.Comp.WalkSpeedModifier, ent.Comp.SprintSpeedModifier);
    }

    #endregion
}

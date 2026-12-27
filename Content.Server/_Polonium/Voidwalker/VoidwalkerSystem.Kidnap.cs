using Content.Server.Body.Components;
using Content.Shared._Polonium.Voidwalker;
using Content.Shared._Polonium.Voidwalker.Components;
using Content.Shared.Bed.Sleep;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Map;

namespace Content.Server._Polonium.Voidwalker;

public sealed partial class VoidwalkerSystem
{
    private void InitializeKidnap()
    {
        SubscribeLocalEvent<VoidwalkerComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<VoidGraspComponent, BeforeDamageChangedEvent>(OnGraspedDamage);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerKidnapActionEvent>(OnKidnap);
        SubscribeLocalEvent<VoidwalkerComponent, VoidwalkerKidnapDoAfterEvent>(OnKidnapDone);
    }

    #region Attacks

    private void OnMeleeHit(Entity<VoidwalkerComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.Handled || args.HitEntities.Count == 0)
            return;

        foreach (var target in args.HitEntities)
        {
            if (_glass.IsGlass(target))
            {
                args.Handled = true;
                _popup.PopupEntity(Loc.GetString("voidwalker-nuzzles-glass", ("glass", target)), ent, ent);
                continue;
            }

            Reveal(ent);
            if (!HasComp<HumanoidProfileComponent>(target))
                continue;

            if (HasComp<VoidedComponent>(target))
            {
                args.Handled = true;
                _status.TryUpdateStatusEffectDuration(target, SleepingSystem.StatusEffectForcedSleeping, ent.Comp.VoidedSleepTime);
                continue;
            }

            if (_mobState.IsDead(target))
                continue;

            var grasp = EnsureComp<VoidGraspComponent>(target);
            grasp.Until = _timing.CurTime + ent.Comp.GraspTime;

            if (_mobState.IsCritical(target))
            {
                args.Handled = true;
                _stun.TryUpdateParalyzeDuration(target, ent.Comp.HelplessStunTime);
            }
            else if (args.Direction == null && HasComp<RespiratorComponent>(target))
            {
                args.BonusDamage += ent.Comp.SuffocatingHit;
            }
        }
    }

    /// <summary>
    /// Keeps a helpless person alive for as long as the walker needs them.
    /// </summary>
    private void OnGraspedDamage(Entity<VoidGraspComponent> ent, ref BeforeDamageChangedEvent args)
    {
        if (_timing.CurTime < ent.Comp.Until && _mobState.IsCritical(ent) && args.Damage.AnyPositive())
            args.Cancelled = true;
    }

    #endregion

    #region Kidnapping

    private void OnKidnap(Entity<VoidwalkerComponent> ent, ref VoidwalkerKidnapActionEvent args)
    {
        if (args.Handled || !CheckNotDiving(ent) || !CanKidnap(ent, args.Target))
            return;

        args.Handled = _doAfter.TryStartDoAfter(new DoAfterArgs(EntityManager, ent, ent.Comp.KidnapTime, new VoidwalkerKidnapDoAfterEvent(), ent, args.Target)
        {
            BreakOnDamage = true,
            DuplicateCondition = DuplicateConditions.SameEvent, // One person at a time
        });

        if (!args.Handled)
            return;

        _popup.PopupEntity(
            Loc.GetString("voidwalker-kidnap-start", ("walker", ent.Owner), ("target", Identity.Entity(args.Target, EntityManager))),
            args.Target,
            PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent):walker} started taking {ToPrettyString(args.Target):target} to the void");
    }

    private void OnKidnapDone(Entity<VoidwalkerComponent> ent, ref VoidwalkerKidnapDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || ent.Comp.Diving || args.Target is not { } target || TerminatingOrDeleted(target) || !CanKidnap(ent, target))
            return;

        args.Handled = true;
        var place = Transform(target).Coordinates;
        if (!_realm.TryTake(target, ent.Comp.KidnapDamageLeft))
            return;

        _audio.PlayPvs(ent.Comp.KidnapSound, place);
        if (ent.Comp.ConvertActionEntity is { } action)
            _charges.AddCharges(action, ent.Comp.ConversionsPerKidnap);

        _adminLog.Add(LogType.Action, LogImpact.Extreme, $"{ToPrettyString(ent):walker} took {ToPrettyString(target):target} to the void from {place}");
    }

    private bool CanKidnap(Entity<VoidwalkerComponent> ent, EntityUid target)
    {
        if (!HasComp<HumanoidProfileComponent>(target) || HasComp<VoidedComponent>(target) || _mobState.IsDead(target))
        {
            Warn(ent, "voidwalker-kidnap-wrong-target");
            return false;
        }

        if (!_mobState.IsCritical(target) && !HasComp<SleepingComponent>(target))
        {
            Warn(ent, "voidwalker-kidnap-conscious");
            return false;
        }

        var coordinates = Transform(target).Coordinates;
        if (_container.IsEntityInContainer(target) || !IsInSpace(coordinates) && FindNebula(coordinates) == null)
        {
            Warn(ent, "voidwalker-kidnap-wrong-place");
            return false;
        }

        return true;
    }

    #endregion
}

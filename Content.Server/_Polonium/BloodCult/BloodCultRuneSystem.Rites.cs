// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Atmos.EntitySystems;
using Content.Server.EUI;
using Content.Server.Ghost;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Administration.Systems;
using Content.Shared.Alert;
using Content.Shared.Atmos.Components;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Player;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// The remaining runes: empowerment, resurrection, barrier, boiling blood and the ritual that calls Nar'Sie.
/// </summary>
public sealed partial class BloodCultRuneSystem
{
    [Dependency] private AlertsSystem _alerts = default!;
    [Dependency] private AppearanceSystem _appearance = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private RejuvenateSystem _rejuvenate = default!;

    [SubscribeLocalEvent]
    private void OnEmpowerInvoked(Entity<CultRuneEmpowerComponent> ent, ref CultRuneInvokedEvent args)
    {
        if (!_cult.IsCultist(args.User))
        {
            args.Problem = Loc.GetString("blood-cult-rune-only-cultists");
            return;
        }

        var empowered = EnsureComp<BloodCultEmpoweredComponent>(args.User);
        empowered.EndTime = _timing.CurTime + empowered.Duration;
        _alerts.ShowAlert(args.User, empowered.Alert);
        _popup.PopupEntity(Loc.GetString("blood-cult-empowered"), args.User, args.User, PopupType.Medium);
    }

    [SubscribeLocalEvent]
    private void OnReviveInvoked(Entity<CultRuneReviveComponent> ent, ref CultRuneInvokedEvent args)
    {
        if (!_rule.TryGetRule(args.User, out var rule))
            return;

        EntityUid? body = null;
        _members.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _members);
        foreach (var member in _members)
        {
            if (member.Comp.Rule == rule.Owner && _cult.IsCultist(member) && _mobState.IsDead(member))
                body = member;
        }

        if (body is not { } dead)
        {
            args.Problem = Loc.GetString("blood-cult-revive-nobody");
            return;
        }

        if (rule.Comp.Souls < ent.Comp.Cost)
        {
            args.Problem = Loc.GetString("blood-cult-revive-souls", ("count", ent.Comp.Cost - rule.Comp.Souls));
            return;
        }

        rule.Comp.Souls -= ent.Comp.Cost;
        _rejuvenate.PerformRejuvenate(dead);
        _popup.PopupEntity(Loc.GetString("blood-cult-revived", ("name", Name(dead))), dead, PopupType.LargeCaution);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} revived {ToPrettyString(dead):target} with a blood cult rune");

        // Somebody who already left as a ghost is asked to come back
        if (_mind.TryGetMind(dead, out _, out var mind)
            && mind.CurrentEntity != dead
            && _player.TryGetSessionById(mind.UserId, out var session))
        {
            _eui.OpenEui(new ReturnToBodyEui(mind, _mind, _player), session);
        }
    }

    [SubscribeLocalEvent]
    private void OnBarrierInvoked(Entity<CultRuneBarrierComponent> ent, ref CultRuneInvokedEvent args)
    {
        Spawn(ent.Comp.Barrier, Transform(ent).Coordinates);
        QueueDel(ent);
    }

    [SubscribeLocalEvent]
    private void OnBloodBoilInvoked(Entity<CultRuneBloodBoilComponent> ent, ref CultRuneInvokedEvent args)
    {
        _mobs.Clear();
        _lookup.GetEntitiesInRange(Transform(ent).Coordinates, ent.Comp.Range, _mobs);
        foreach (var mob in _mobs)
        {
            if (_cult.IsMember(mob) || _mobState.IsDead(mob) || !_examine.InRangeUnOccluded(ent.Owner, mob.Owner, ent.Comp.Range))
                continue;

            _damageable.TryChangeDamage(mob.Owner, ent.Comp.Damage, origin: args.User);
            if (HasComp<FlammableComponent>(mob))
                _flammable.AdjustFireStacks(mob.Owner, ent.Comp.FireStacks, true);

            _popup.PopupEntity(Loc.GetString("blood-cult-blood-boil"), mob, mob, PopupType.LargeCaution);
            _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(args.User):player} boiled the blood of {ToPrettyString(mob):target}");
        }

        _audio.PlayPvs(ent.Comp.Sound, Transform(ent).Coordinates);
        QueueDel(ent);
    }

    #region Nar'Sie

    [SubscribeLocalEvent]
    private void OnRendingInvoked(Entity<CultRuneRendingComponent> ent, ref CultRuneInvokedEvent args)
    {
        if (!_rule.TryGetRule(args.User, out var rule))
            return;

        if (rule.Comp.Power < rule.Comp.FullPower)
        {
            args.Problem = Loc.GetString("blood-cult-narsie-power", ("power", rule.Comp.Power));
            return;
        }

        if (rule.Comp.NarsieSummoned || ent.Comp.Ritual != null)
        {
            args.Problem = Loc.GetString("blood-cult-narsie-active");
            return;
        }

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.Time, new BloodCultRendingDoAfterEvent(), ent, ent)
        {
            BreakOnMove = true,
        };
        if (!_doAfter.TryStartDoAfter(doAfter, out var id))
        {
            args.Problem = Loc.GetString("blood-cult-narsie-active");
            return;
        }

        ent.Comp.Ritual = id;
        // The crew has to be able to find the rune and stop the ritual
        if (_structures.IsConcealed(ent))
            _structures.SetConcealed((ent, Comp<BloodCultConcealableComponent>(ent)), false);

        ent.Comp.NextCheck = _timing.CurTime + ent.Comp.CheckInterval;
        _appearance.SetData(ent, CultStructureVisuals.Active, true);

        _chat.DispatchGlobalAnnouncement(
            Loc.GetString("blood-cult-narsie-started", ("location", GetLocation(ent)), ("seconds", (int) ent.Comp.Time.TotalSeconds)),
            Loc.GetString("blood-cult-announcement-sender"),
            announcementSound: ent.Comp.StartSound,
            colorOverride: Color.Red);
        _chatManager.SendAdminAlert(Loc.GetString("blood-cult-admin-narsie", ("name", Name(args.User)), ("location", GetLocation(ent))));
        _adminLog.Add(LogType.Action, LogImpact.Extreme, $"{ToPrettyString(args.User):player} started summoning Nar'Sie at {GetLocation(ent)}");
    }

    private void UpdateRending()
    {
        var query = EntityQueryEnumerator<CultRuneRendingComponent, CultRuneComponent>();
        while (query.MoveNext(out var uid, out var rending, out var rune))
        {
            if (rending.Ritual is not { } ritual || _timing.CurTime < rending.NextCheck)
                continue;

            rending.NextCheck = _timing.CurTime + rending.CheckInterval;
            // A deleted invoker takes the do-after along, and nobody hears that it ended
            if (!_doAfter.IsRunning(ritual))
                StopRending((uid, rending));
            else if (GetInvokers((uid, rune), ritual.Uid).Count < rune.RequiredInvokers)
                _doAfter.Cancel(ritual);
        }
    }

    [SubscribeLocalEvent]
    private void OnRendingFinished(Entity<CultRuneRendingComponent> ent, ref BloodCultRendingDoAfterEvent args)
    {
        if (args.Handled || ent.Comp.Ritual == null)
            return;

        args.Handled = true;
        if (args.Cancelled
            || !TryComp<CultRuneComponent>(ent, out var rune)
            || GetInvokers((ent, rune), args.User).Count < rune.RequiredInvokers
            || !_rule.TryGetRule(args.User, out var rule))
        {
            StopRending(ent);
            return;
        }

        ent.Comp.Ritual = null;
        Spawn(ent.Comp.Summon, Transform(ent).Coordinates);
        _adminLog.Add(LogType.Action, LogImpact.Extreme, $"{ToPrettyString(args.User):player} summoned Nar'Sie");
        _rule.OnNarsieSummoned(rule);
        QueueDel(ent);
    }

    // Scraping off or blessing the rune ends the ritual too
    [SubscribeLocalEvent]
    private void OnRendingShutdown(Entity<CultRuneRendingComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Ritual != null)
            StopRending(ent);
    }

    private void StopRending(Entity<CultRuneRendingComponent> ent)
    {
        ent.Comp.Ritual = null;
        if (!TerminatingOrDeleted(ent))
            _appearance.SetData(ent, CultStructureVisuals.Active, false);

        _chat.DispatchGlobalAnnouncement(Loc.GetString("blood-cult-narsie-stopped"), Loc.GetString("blood-cult-announcement-sender"), colorOverride: Color.Red);
        _adminLog.Add(LogType.Action, LogImpact.High, $"The ritual of summoning Nar'Sie was interrupted");
    }

    #endregion
}

using System.Numerics;
using Content.Server.Administration;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Lightning;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.Actions.Components;
using Content.Shared.Database;
using Content.Shared.Emag.Systems;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server._Polonium.PulseDemon;

public sealed partial class PulseDemonSystem
{
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private ExplosionSystem _explosion = default!;
    [Dependency] private LightningSystem _lightning = default!;
    [Dependency] private QuickDialogSystem _dialog = default!;

    private void InitializeAbilities()
    {
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonCycleCameraActionEvent>(OnCycleCamera);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonWhisperActionEvent>(OnWhisper);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonToggleDrainActionEvent>(OnToggleDrain);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonToggleSelfSustainActionEvent>(OnToggleSelfSustain);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonToggleStrongShocksActionEvent>(OnToggleStrongShocks);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonCableHopActionEvent>(OnCableHop);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonEmagActionEvent>(OnEmag);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonEmpActionEvent>(OnEmpAbility);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonOverloadActionEvent>(OnOverload);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonRemoteHijackActionEvent>(OnRemoteHijack);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonRemoteDrainActionEvent>(OnRemoteDrain);
    }

    /// <summary>
    /// Takes the price of an ability that worked and gives the demon away if it has to.
    /// Whether it can afford it was checked before the ability was used.
    /// </summary>
    private void Pay(Entity<PulseDemonComponent> ent, Entity<ActionComponent> action)
    {
        if (!TryComp<PulseDemonActionComponent>(action, out var ability))
            return;

        ChangeCharge(ent, -ability.Cost);
        Reveal(ent, ability.RevealTime);
    }

    private void Fail(EntityUid uid, string message)
    {
        _popup.PopupEntity(Loc.GetString(message), uid, uid, PopupType.SmallCaution);
    }

    #region Switches

    private void OnToggleDrain(Entity<PulseDemonComponent> ent, ref PulseDemonToggleDrainActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.Draining = !ent.Comp.Draining;
        AfterSwitch(ent, args.Action, ent.Comp.Draining, ent.Comp.Draining ? "pulse-demon-drain-on" : "pulse-demon-drain-off");
    }

    private void OnToggleSelfSustain(Entity<PulseDemonComponent> ent, ref PulseDemonToggleSelfSustainActionEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.SelfSustaining && ent.Comp.Cable == null && ent.Comp.Machine == null)
        {
            Fail(ent, "pulse-demon-sustain-needs-cable");
            return;
        }

        args.Handled = true;
        ent.Comp.SelfSustaining = !ent.Comp.SelfSustaining;
        AfterSwitch(ent, args.Action, ent.Comp.SelfSustaining, ent.Comp.SelfSustaining ? "pulse-demon-sustain-on" : "pulse-demon-sustain-off");
    }

    private void OnToggleStrongShocks(Entity<PulseDemonComponent> ent, ref PulseDemonToggleStrongShocksActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        ent.Comp.StrongShocks = !ent.Comp.StrongShocks;
        AfterSwitch(ent, args.Action, ent.Comp.StrongShocks, ent.Comp.StrongShocks ? "pulse-demon-shocks-on" : "pulse-demon-shocks-off");
    }

    private void AfterSwitch(Entity<PulseDemonComponent> ent, Entity<ActionComponent> action, bool on, string message)
    {
        Dirty(ent);
        _actions.SetToggled(action.AsNullable(), on);
        _popup.PopupEntity(Loc.GetString(message), ent, ent);
    }

    #endregion

    private void OnWhisper(Entity<PulseDemonComponent> ent, ref PulseDemonWhisperActionEvent args)
    {
        if (args.Handled || !TryComp<ActorComponent>(ent, out var actor))
            return;

        var target = args.Target;
        if (!_mobState.IsAlive(target) || !HasComp<ActorComponent>(target))
        {
            Fail(ent, "pulse-demon-whisper-no-mind");
            return;
        }

        args.Handled = true;
        _dialog.OpenDialog(actor.PlayerSession,
            Loc.GetString("pulse-demon-whisper-title"),
            Loc.GetString("pulse-demon-whisper-prompt", ("target", target)),
            (string message) => Whisper(ent, target, message));
    }

    private void OnCableHop(Entity<PulseDemonComponent> ent, ref PulseDemonCableHopActionEvent args)
    {
        if (args.Handled)
            return;

        if (_transform.GetGrid(args.Target) is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
        {
            Fail(ent, "pulse-demon-hop-no-cable");
            return;
        }

        EntityUid? cable = null;
        var tile = Map.LocalToTile(gridUid, grid, args.Target);
        var anchored = Map.GetAnchoredEntitiesEnumerator(gridUid, grid, tile);
        while (cable == null && anchored.MoveNext(out var uid))
        {
            if (CableQuery.HasComp(uid))
                cable = uid;
        }

        if (cable == null)
        {
            Fail(ent, "pulse-demon-hop-no-cable");
            return;
        }

        // The lightning shocks whoever stands in its way. It has to be made before the demon is there.
        args.Handled = true;
        _lightning.ShootLightning(ent, cable.Value, ent.Comp.HopLightning, false);
        _physics.SetLinearVelocity(ent, Vector2.Zero);
        _transform.SetCoordinates(ent, Map.GridTileToLocal(gridUid, grid, tile));
        Pay(ent, args.Action);
        Scan(ent, Transform(ent));
    }

    private void OnEmag(Entity<PulseDemonComponent> ent, ref PulseDemonEmagActionEvent args)
    {
        if (args.Handled)
            return;

        if (!IsPoweredByHijackedApc(ent, args.Target))
        {
            Fail(ent, "pulse-demon-not-powered-by-apc");
            return;
        }

        if (!_emag.TryEmagEffect(ent.Owner, ent, args.Target))
        {
            Fail(ent, "pulse-demon-emag-failed");
            return;
        }

        args.Handled = true;
        Pay(ent, args.Action);
    }

    private void OnEmpAbility(Entity<PulseDemonComponent> ent, ref PulseDemonEmpActionEvent args)
    {
        if (args.Handled)
            return;

        if (!_transform.InRange(Transform(ent.Comp.Camera ?? ent.Owner).Coordinates, args.Target, ent.Comp.EmpViewRange))
        {
            Fail(ent, "pulse-demon-emp-too-far");
            return;
        }

        args.Handled = true;
        _emp.EmpPulse(args.Target, ent.Comp.EmpRange, ent.Comp.EmpEnergy, ent.Comp.EmpDuration, ent, false);
        Pay(ent, args.Action);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):player} made an EMP at {args.Target:coordinates} as a pulse demon");
    }

    private void OnRemoteHijack(Entity<PulseDemonComponent> ent, ref PulseDemonRemoteHijackActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TryHijack(ent, args.Target))
        {
            Fail(ent, "pulse-demon-hijack-failed");
            return;
        }

        args.Handled = true;
        Pay(ent, args.Action);
    }

    private void OnRemoteDrain(Entity<PulseDemonComponent> ent, ref PulseDemonRemoteDrainActionEvent args)
    {
        if (args.Handled)
            return;

        if (!_netBatteryQuery.HasComp(args.Target) || !_batteryQuery.HasComp(args.Target))
        {
            Fail(ent, "pulse-demon-drain-no-source");
            return;
        }

        // Paid first, so that a full demon has room for what it takes.
        args.Handled = true;
        Pay(ent, args.Action);
        var drained = Drain(ent, args.Target, ent.Comp.RemoteDrainMultiplier);
        _audio.PlayPvs(ent.Comp.ZapSound, args.Target);
        _popup.PopupEntity(Loc.GetString("pulse-demon-drained", ("amount", drained / 1000f)), ent, ent);
    }

    #region Overloading

    private void OnOverload(Entity<PulseDemonComponent> ent, ref PulseDemonOverloadActionEvent args)
    {
        if (args.Handled)
            return;

        if (!IsPoweredByHijackedApc(ent, args.Target))
        {
            Fail(ent, "pulse-demon-not-powered-by-apc");
            return;
        }

        // The core would take the player of the station AI with it.
        if (!_receiverQuery.Comp(args.Target).Powered || HasComp<PulseDemonOverloadComponent>(args.Target) || HasComp<StationAiCoreComponent>(args.Target))
        {
            Fail(ent, "pulse-demon-overload-failed");
            return;
        }

        args.Handled = true;
        AddComp(args.Target, new PulseDemonOverloadComponent
        {
            Demon = ent,
            ExplodesAt = _timing.CurTime + ent.Comp.OverloadDelay,
            Explosion = ent.Comp.OverloadExplosion,
            Intensity = ent.Comp.OverloadIntensity,
            Slope = ent.Comp.OverloadSlope,
            MaxTileIntensity = ent.Comp.OverloadMaxTileIntensity,
            Breach = CompOrNull<PulseDemonActionComponent>(args.Action)?.Level >= ent.Comp.OverloadBreachLevel,
        });

        _audio.PlayPvs(ent.Comp.ZapSound, args.Target);
        _popup.PopupEntity(Loc.GetString("pulse-demon-overload-warning", ("machine", args.Target)), args.Target, PopupType.LargeCaution);
        Pay(ent, args.Action);
        _adminLog.Add(LogType.Action, LogImpact.High, $"{ToPrettyString(ent):player} is overloading {ToPrettyString(args.Target):target} as a pulse demon");
    }

    private void UpdateOverloads()
    {
        var query = EntityQueryEnumerator<PulseDemonOverloadComponent>();
        while (query.MoveNext(out var uid, out var overload))
        {
            if (overload.ExplodesAt > _timing.CurTime)
                continue;

            RemCompDeferred(uid, overload);

            // Cutting the power in time saves the machine.
            if (!_receiverQuery.TryComp(uid, out var receiver) || !receiver.Powered)
            {
                _popup.PopupEntity(Loc.GetString("pulse-demon-overload-stopped", ("machine", uid)), uid);
                continue;
            }

            _explosion.QueueExplosion(uid,
                overload.Explosion,
                overload.Intensity,
                overload.Slope,
                overload.MaxTileIntensity,
                overload.Breach ? 1f : 0f,
                overload.Breach ? int.MaxValue : 0,
                overload.Breach,
                TerminatingOrDeleted(overload.Demon) ? null : overload.Demon);
            _damageable.ChangeDamage(uid, overload.Damage, true);
        }
    }

    #endregion
}

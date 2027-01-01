using System.Linq;
using Content.Server.Power.Components;
using Content.Server.Power.NodeGroups;
using Content.Server.Store.Systems;
using Content.Server.SurveillanceCamera;
using Content.Shared._Polonium.PulseDemon;
using Content.Shared.APC;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Electrocution;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Silicons.StationAi;
using Content.Shared.Store;
using Content.Shared.SurveillanceCamera.Components;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.PulseDemon;

/// <summary>
/// Hijacking APCs and using the machines they power, the same ones a station AI could use.
/// </summary>
public sealed partial class PulseDemonSystem
{
    [Dependency] private StoreSystem _store = default!;
    [Dependency] private SurveillanceCameraSystem _camera = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ViewSubscriberSystem _viewSubscriber = default!;

    [Dependency] private EntityQuery<ApcPowerReceiverComponent> _receiverQuery = default!;
    [Dependency] private EntityQuery<StationAiWhitelistComponent> _aiWhitelistQuery = default!;

    private void InitializeControl()
    {
        SubscribeLocalEvent<PulseDemonComponent, InRangeOverrideEvent>(OnInRange);
        SubscribeLocalEvent<PulseDemonComponent, PulseDemonHijackDoAfterEvent>(OnHijacked);
        SubscribeLocalEvent<PulseDemonHijackedApcComponent, ComponentShutdown>(OnApcFreed);
        SubscribeLocalEvent<PulseDemonHijackedApcComponent, ExaminedEvent>(OnApcExamined);
        SubscribeLocalEvent<DoorBoltComponent, GetVerbsEvent<AlternativeVerb>>(OnDoorVerbs);
        SubscribeLocalEvent<SurveillanceCameraDeactivateEvent>(OnCameraDeactivated);
        SubscribeLocalEvent<PulseDemonComponent, PlayerDetachedEvent>(OnPlayerDetached);
    }

    #region Hijacking

    public bool TryHijack(Entity<PulseDemonComponent> ent, EntityUid apc)
    {
        if (!_apcQuery.HasComp(apc)
            || HasComp<PulseDemonHijackedApcComponent>(apc)
            || TryComp<DoAfterComponent>(ent, out var doAfters) && doAfters.DoAfters.Values.Any(known => known is { Cancelled: false, Completed: false }))
            return false;

        var args = new DoAfterArgs(EntityManager, ent, ent.Comp.HijackTime, new PulseDemonHijackDoAfterEvent(), ent, apc)
        {
            Hidden = true,
            BreakOnMove = true,
            NeedHand = false,
            RequireCanInteract = false,
            DistanceThreshold = null,
        };

        if (!_doAfter.TryStartDoAfter(args))
            return false;

        _popup.PopupEntity(Loc.GetString("pulse-demon-hijack-start"), ent, ent);
        return true;
    }

    private void OnHijacked(Entity<PulseDemonComponent> ent, ref PulseDemonHijackDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled || args.Target is not { } apc || !_apcQuery.HasComp(apc) || HasComp<PulseDemonHijackedApcComponent>(apc))
            return;

        args.Handled = true;
        AddComp(apc, new PulseDemonHijackedApcComponent { Demon = ent });
        ent.Comp.HijackedApcs.Add(apc);
        ent.Comp.InHijackedApc |= ent.Comp.Machine == apc;
        Dirty(ent);

        _store.TryAddCurrency(new Dictionary<ProtoId<CurrencyPrototype>, FixedPoint2> { [ent.Comp.Currency] = 1 }, ent);
        if (GetRole(ent) is { } role)
            role.Comp.HijackedApcs++;

        _audio.PlayPvs(ent.Comp.ZapSound, apc);
        _popup.PopupEntity(Loc.GetString("pulse-demon-hijack-done", ("count", ent.Comp.HijackedApcs.Count)), ent, ent, PopupType.Medium);
        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(ent):player} hijacked {ToPrettyString(apc):target} as a pulse demon");
    }

    private void OnApcFreed(Entity<PulseDemonHijackedApcComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent.Comp.Demon) || !TryComp<PulseDemonComponent>(ent.Comp.Demon, out var comp))
            return;

        var demon = new Entity<PulseDemonComponent>(ent.Comp.Demon, comp);
        if (comp.Machine == ent.Owner)
            SetMachine(demon, null);

        if (!comp.HijackedApcs.Remove(ent))
            return;

        ChangeCharge(demon, 0f);
        Dirty(demon);
        _popup.PopupEntity(Loc.GetString("pulse-demon-apc-lost"), demon, demon, PopupType.MediumCaution);
    }

    private void OnApcExamined(Entity<PulseDemonHijackedApcComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushMarkup(Loc.GetString("pulse-demon-apc-examine"));
    }

    #endregion

    #region Machines

    /// <summary>
    /// Whether the APC the demon is in is hijacked and powers this machine.
    /// </summary>
    public bool IsPoweredByHijackedApc(Entity<PulseDemonComponent> ent, EntityUid machine)
    {
        return ent.Comp.InHijackedApc
            && _receiverQuery.TryComp(machine, out var receiver)
            && receiver.Provider?.Net is ApcNet net
            && _netBatteryQuery.TryComp(ent.Comp.Machine, out var battery)
            && net.Apcs.Contains(battery);
    }

    public override bool IsControlled(Entity<PulseDemonComponent> ent, EntityUid target)
    {
        return ent.Comp.InHijackedApc
            && (target == ent.Comp.Machine || _aiWhitelistQuery.TryComp(target, out var whitelist) && whitelist.Enabled && IsPoweredByHijackedApc(ent, target));
    }

    private void OnInRange(Entity<PulseDemonComponent> ent, ref InRangeOverrideEvent args)
    {
        args.Handled = true;
        args.InRange = args.Target == ent.Owner || IsControlled(ent, args.Target);
    }

    private void LoseControl(Entity<PulseDemonComponent> ent)
    {
        StopCamera(ent);
        _ui.CloseUserUis(ent.Owner);
    }

    /// <summary>
    /// The things a station AI does with doors from its radial menu.
    /// </summary>
    private void OnDoorVerbs(Entity<DoorBoltComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        var user = args.User;
        if (!args.CanInteract || !args.CanAccess || !TryComp<PulseDemonComponent>(user, out var demon) || !IsControlled((user, demon), ent))
            return;

        var bolted = ent.Comp.BoltsDown;
        AddDoorVerb(ref args, bolted ? "pulse-demon-verb-unbolt" : "pulse-demon-verb-bolt", new StationAiBoltEvent { Bolted = !bolted });

        if (TryComp<ElectrifiedComponent>(ent, out var electrified))
        {
            AddDoorVerb(ref args,
                electrified.Enabled ? "pulse-demon-verb-unelectrify" : "pulse-demon-verb-electrify",
                new StationAiElectrifiedEvent { Electrified = !electrified.Enabled });
        }

        if (TryComp<AirlockComponent>(ent, out var airlock))
        {
            AddDoorVerb(ref args,
                airlock.EmergencyAccess ? "pulse-demon-verb-emergency-off" : "pulse-demon-verb-emergency-on",
                new StationAiEmergencyAccessEvent { EmergencyAccess = !airlock.EmergencyAccess });
        }
    }

    private void AddDoorVerb(ref GetVerbsEvent<AlternativeVerb> args, LocId text, BaseStationAiAction action)
    {
        var user = args.User;
        var door = args.Target;
        action.User = user;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(text),
            Act = () =>
            {
                if (TryComp<PulseDemonComponent>(user, out var demon) && IsControlled((user, demon), door))
                    RaiseLocalEvent(door, (object) action);
            },
        });
    }

    #endregion

    #region Cameras

    private void OnCycleCamera(Entity<PulseDemonComponent> ent, ref PulseDemonCycleCameraActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        // In the order of their ids, so that every camera gets its turn and the last one leads back to the APC.
        EntityUid? next = null;
        foreach (var camera in GetCameras(ent))
        {
            if ((ent.Comp.Camera == null || camera.CompareTo(ent.Comp.Camera.Value) > 0) && (next == null || camera.CompareTo(next.Value) < 0))
                next = camera;
        }

        if (next == null && ent.Comp.Camera == null)
        {
            _popup.PopupEntity(Loc.GetString("pulse-demon-no-cameras"), ent, ent);
            return;
        }

        StopCamera(ent);
        if (next is not { } target)
            return;

        _camera.AddActiveViewer(target, ent);
        _eye.SetTarget(ent, target);
        ent.Comp.Camera = target;
    }

    private IEnumerable<EntityUid> GetCameras(Entity<PulseDemonComponent> ent)
    {
        foreach (var machine in GetPoweredMachines(ent))
        {
            if (TryComp<SurveillanceCameraComponent>(machine, out var camera) && camera.Active)
                yield return machine;
        }
    }

    /// <summary>
    /// Everything the APC the demon is in gives power to.
    /// </summary>
    private IEnumerable<EntityUid> GetPoweredMachines(Entity<PulseDemonComponent> ent)
    {
        if (!ent.Comp.InHijackedApc
            || !TryComp<ApcPowerProviderComponent>(ent.Comp.Machine, out var own)
            || own.Net is not ApcNet net)
            yield break;

        foreach (var provider in net.Providers)
        {
            foreach (var receiver in provider.LinkedReceivers)
            {
                yield return receiver.Owner;
            }
        }
    }

    private void StopCamera(Entity<PulseDemonComponent> ent)
    {
        if (ent.Comp.Camera is not { } camera)
            return;

        ent.Comp.Camera = null;
        if (!TerminatingOrDeleted(ent))
            _eye.SetTarget(ent, null);
        if (!TerminatingOrDeleted(camera))
            _camera.RemoveActiveViewer(camera, ent);
    }

    /// <summary>
    /// The camera sends its surroundings to a session, so the next player, or the same one after a reconnect, wouldn't see anything.
    /// </summary>
    private void OnPlayerDetached(Entity<PulseDemonComponent> ent, ref PlayerDetachedEvent args)
    {
        if (ent.Comp.Camera is not { } camera)
            return;

        StopCamera(ent);
        _viewSubscriber.RemoveViewSubscriber(camera, args.Player);
    }

    private void OnCameraDeactivated(SurveillanceCameraDeactivateEvent args)
    {
        var query = EntityQueryEnumerator<PulseDemonComponent>();
        while (query.MoveNext(out var uid, out var demon))
        {
            if (demon.Camera == args.Camera)
                StopCamera((uid, demon));
        }
    }

    #endregion
}

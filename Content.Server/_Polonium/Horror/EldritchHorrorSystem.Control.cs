using Content.Server._Polonium.MindTakeover;
using Content.Server.Ghost.Roles.Components;
using Content.Shared._Polonium.Body;
using Content.Shared._Polonium.Horror;
using Content.Shared._Polonium.Horror.Components;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Database;
using Content.Shared.Mindshield;
using Content.Shared.Popups;

namespace Content.Server._Polonium.Horror;

public sealed partial class EldritchHorrorSystem
{
    [Dependency] private AwarenessSystem _awareness = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private MindTakeoverSystem _takeover = default!;

    private void InitializeControl()
    {
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorTakeControlActionEvent>(OnTakeControl);
        SubscribeLocalEvent<EldritchHorrorComponent, HorrorReleaseControlActionEvent>(OnReleaseControl);
        SubscribeLocalEvent<EldritchHorrorComponent, MindTakeoverStartedEvent>(OnTakeoverStarted);
        SubscribeLocalEvent<EldritchHorrorComponent, MindTakeoverEndedEvent>(OnTakeoverEnded);
        SubscribeLocalEvent<EldritchHorrorComponent, MindTakeoverShieldedEvent>(OnTakeoverShielded);
        SubscribeLocalEvent<CaptiveMindComponent, HorrorResistControlActionEvent>(OnResist);
    }

    private void OnTakeControl(Entity<EldritchHorrorComponent> ent, ref HorrorTakeControlActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host || !CanAct(ent, host))
            return;

        if (IsOut(host) || HasComp<CryostorageContainedComponent>(host))
        {
            Warn(ent, "horror-control-unconscious");
            return;
        }

        if (!_mind.TryGetMind(host, out _, out _))
        {
            Warn(ent, "horror-control-no-mind");
            return;
        }

        _mindShield.GetMindshieldStatus(host, out var shielded, out _);
        if (shielded)
        {
            Warn(ent, "horror-control-shielded");
            return;
        }

        args.Handled = TakeControl(ent);
        if (!args.Handled)
            Warn(ent, "horror-control-blocked");
    }

    private bool IsOut(EntityUid host)
    {
        return _awareness.IsUnresponsive(host) || _mobState.IsIncapacitated(host);
    }

    public bool TakeControl(Entity<EldritchHorrorComponent> ent)
    {
        if (ent.Comp.Host is not { } host || !_takeover.TryStart(ent, host, ent.Comp.CaptiveMindPrototype, out var captive))
            return false;

        Tell(ent, "horror-control-start");
        _popup.PopupEntity(Loc.GetString("horror-control-start-host"), captive.Value, captive.Value, PopupType.LargeCaution);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(ent):horror} took control of {ToPrettyString(host):host}");
        _chatManager.SendAdminAlert(Loc.GetString("horror-admin-control", ("target", Name(host))));
        return true;
    }

    private void OnReleaseControl(Entity<EldritchHorrorComponent> ent, ref HorrorReleaseControlActionEvent args)
    {
        if (args.Handled || !ent.Comp.Controlling)
            return;

        args.Handled = true;
        EndControl(ent, "horror-control-end");
    }

    private void EndControl(Entity<EldritchHorrorComponent> ent, LocId message)
    {
        if (ent.Comp.Host is not { } host)
            return;

        ReleaseControl(ent);
        Tell(ent, message);
        _popup.PopupEntity(Loc.GetString("horror-control-end-host"), host, host, PopupType.Large);
    }

    private void ReleaseControl(Entity<EldritchHorrorComponent> ent)
    {
        if (ent.Comp is { Controlling: true, Host: { } host })
            _takeover.End(host);
    }

    private void OnTakeoverStarted(Entity<EldritchHorrorComponent> ent, ref MindTakeoverStartedEvent args)
    {
        ent.Comp.Controlling = true;
        ent.Comp.Resisted = false;
        ent.Comp.ControlEnd = _timing.CurTime + ent.Comp.ControlTime;
        RemComp<GhostTakeoverAvailableComponent>(ent);
        AddBroodChannel(args.Body);
        RefreshActions(ent);
    }

    private void OnTakeoverEnded(Entity<EldritchHorrorComponent> ent, ref MindTakeoverEndedEvent args)
    {
        ent.Comp.Controlling = false;
        if (!TerminatingOrDeleted(ent))
            EnsureComp<GhostTakeoverAvailableComponent>(ent);

        RefreshActions(ent);
        if (!TerminatingOrDeleted(args.Body))
            RemoveBroodChannel(args.Body);

        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):horror} released control of {ToPrettyString(args.Body):host}");
    }

    private void OnTakeoverShielded(Entity<EldritchHorrorComponent> ent, ref MindTakeoverShieldedEvent args)
    {
        EndControl(ent, "horror-control-shielded");
    }

    private void UpdateControl(Entity<EldritchHorrorComponent> ent, TimeSpan now)
    {
        if (!ent.Comp.Controlling || ent.Comp.Host is not { } host || !TryComp<MindTakeoverComponent>(host, out var takeover))
            return;

        if (now >= ent.Comp.ControlEnd)
            EndControl(ent, ent.Comp.Resisted ? "horror-control-resisted" : "horror-control-end");
        else if (takeover.Damage >= ent.Comp.ControlBreakDamage)
            EndControl(ent, "horror-control-hit");
        else if (IsOut(host))
            EndControl(ent, "horror-control-unconscious");
        else if (IsSugared(host))
            EndControl(ent, "horror-sugar");
    }

    private void OnResist(Entity<CaptiveMindComponent> ent, ref HorrorResistControlActionEvent args)
    {
        if (args.Handled || !TryGetHorror(ent.Comp.Body, out var horror) || horror.Comp.Resisted)
            return;

        args.Handled = true;
        horror.Comp.Resisted = true;
        var end = _timing.CurTime + _random.Next(horror.Comp.ResistMin, horror.Comp.ResistMax);
        if (end < horror.Comp.ControlEnd)
            horror.Comp.ControlEnd = end;

        _popup.PopupEntity(Loc.GetString("horror-resist"), ent, ent, PopupType.Medium);
        Warn(horror, "horror-resist-felt");
    }
}

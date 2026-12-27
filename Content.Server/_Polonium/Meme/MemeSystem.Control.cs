using Content.Server._Polonium.MindTakeover;
using Content.Shared._Polonium.Meme;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Database;
using Content.Shared.Eye;
using Content.Shared.Popups;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private MindTakeoverSystem _takeover = default!;
    [Dependency] private SharedEyeSystem _eye = default!;

    private void InitializeControl()
    {
        SubscribeLocalEvent<MemeComponent, MemeTakeControlActionEvent>(OnTakeControl);
        SubscribeLocalEvent<MemeComponent, MemeReleaseControlActionEvent>(OnReleaseControl);
        SubscribeLocalEvent<MemeComponent, MindTakeoverStartedEvent>(OnTakeoverStarted);
        SubscribeLocalEvent<MemeComponent, MindTakeoverEndedEvent>(OnTakeoverEnded);
        SubscribeLocalEvent<MemeComponent, MindTakeoverShieldedEvent>(OnTakeoverShielded);
        SubscribeLocalEvent<MemeHostComponent, GetVisMaskEvent>(OnHostGetVisMask);
        SubscribeLocalEvent<MemeCaptiveComponent, GetVisMaskEvent>(OnCaptiveGetVisMask);
        SubscribeLocalEvent<MemeCaptiveComponent, MemeResistActionEvent>(OnResist);
    }

    private void OnTakeControl(Entity<MemeComponent> ent, ref MemeTakeControlActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host)
            return;

        if (IsAbsent(host) || _awareness.IsOblivious(host) || _mobState.IsIncapacitated(host))
        {
            Warn(ent, "meme-control-unconscious");
            return;
        }

        if (IsShielded(host))
        {
            Warn(ent, "meme-target-shielded");
            return;
        }

        if (HasComp<CryostorageContainedComponent>(host))
        {
            Warn(ent, "meme-control-pod");
            return;
        }

        args.Handled = TakeControl(ent, host);
    }

    private bool IsDriven(Entity<MemeHostComponent> ent, out Entity<MemeComponent> meme)
    {
        return TryGetMeme(ent, out meme) && meme.Comp.Controlling;
    }

    /// <summary>
    /// The action that gives the body back is inside the anomaly, which only the anomaly and ghosts are sent.
    /// </summary>
    private void OnHostGetVisMask(Entity<MemeHostComponent> ent, ref GetVisMaskEvent args)
    {
        if (IsDriven(ent, out _))
            args.VisibilityMask |= (int) VisibilityFlags.Memetic;
    }

    private void OnCaptiveGetVisMask(Entity<MemeCaptiveComponent> ent, ref GetVisMaskEvent args)
    {
        args.VisibilityMask |= (int) VisibilityFlags.Memetic;
    }

    /// <summary>
    /// Moves the anomaly's mind into the host's body and locks the host's own mind inside it.
    /// </summary>
    public bool TakeControl(Entity<MemeComponent> ent, EntityUid host)
    {
        if (ent.Comp.Controlling
            || !TryComp<MemeHostComponent>(host, out var comp)
            || !_takeover.TryStart(ent, host, ent.Comp.CaptivePrototype, out var captive))
            return false;

        _eye.RefreshVisibilityMask(host);
        _ui.SetUiState(ent.Owner, MemeUiKey.People, null);
        ent.Comp.ControlEnd = _timing.CurTime + ent.Comp.ControlTime;
        ent.Comp.Order = null;
        ent.Comp.BorrowMouth = false;
        _actions.AddAction(host, ref comp.ReleaseActionEntity, comp.ReleaseAction, ent);

        _popup.PopupEntity(Loc.GetString("meme-control-start"), host, host, PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("meme-control-start-host"), captive.Value, captive.Value, PopupType.LargeCaution);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(ent):meme} took control of {ToPrettyString(host):host}");
        _chatManager.SendAdminAlert(Loc.GetString("meme-admin-control", ("target", Name(host))));
        return true;
    }

    private void OnReleaseControl(Entity<MemeComponent> ent, ref MemeReleaseControlActionEvent args)
    {
        if (args.Handled || !ent.Comp.Controlling)
            return;

        args.Handled = true;
        EndControl(ent, "meme-control-end");
    }

    private void EndControl(Entity<MemeComponent> ent, LocId message)
    {
        if (ent.Comp.Host is not { } host)
            return;

        ReleaseControl(ent);
        Tell(ent, message);
        _popup.PopupEntity(Loc.GetString("meme-control-end-host"), host, host, PopupType.Large);
    }

    /// <summary>
    /// Gives the body back to its owner and puts the anomaly's mind back into the anomaly.
    /// </summary>
    public void ReleaseControl(Entity<MemeComponent> ent)
    {
        if (ent.Comp.Controlling && ent.Comp.Host is { } host)
            _takeover.End(host);
    }

    private void OnTakeoverStarted(Entity<MemeComponent> ent, ref MindTakeoverStartedEvent args)
    {
        ent.Comp.Controlling = true;
    }

    private void OnTakeoverEnded(Entity<MemeComponent> ent, ref MindTakeoverEndedEvent args)
    {
        ent.Comp.Controlling = false;
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):meme} released control of {ToPrettyString(args.Body):host}");
        if (TerminatingOrDeleted(args.Body) || !TryComp<MemeHostComponent>(args.Body, out var comp))
            return;

        _eye.RefreshVisibilityMask(args.Body);
        _actions.RemoveAction(args.Body, comp.ReleaseActionEntity);
        QueueDel(comp.ReleaseActionEntity);
        comp.ReleaseActionEntity = null;
    }

    private void OnTakeoverShielded(Entity<MemeComponent> ent, ref MindTakeoverShieldedEvent args)
    {
        EndControl(ent, "meme-target-shielded");
    }

    private void UpdateControl(Entity<MemeComponent> ent, TimeSpan now)
    {
        if (!ent.Comp.Controlling || ent.Comp.Host is not { } host || !TryComp<MindTakeoverComponent>(host, out var takeover))
            return;

        if (now >= ent.Comp.ControlEnd)
            EndControl(ent, "meme-control-end");
        else if (takeover.Damage >= ent.Comp.ControlBreakDamage || _mobState.IsIncapacitated(host))
            EndControl(ent, "meme-control-hit");
        else if (IsMedicated(host))
            EndControl(ent, "meme-silenced");
        else if (IsShielded(host))
            EndControl(ent, "meme-target-shielded");
    }

    private void OnResist(Entity<MemeCaptiveComponent> ent, ref MemeResistActionEvent args)
    {
        if (args.Handled
            || CompOrNull<CaptiveMindComponent>(ent)?.Body is not { } host
            || !TryComp<MemeHostComponent>(host, out var comp)
            || !IsDriven((host, comp), out var meme))
            return;

        args.Handled = true;
        meme.Comp.ControlEnd -= meme.Comp.ResistTime;
        _jitter.DoJitter(host, meme.Comp.ResistTwitchTime, true);
        _status.TryUpdateStatusEffectDuration(host, Stutter, meme.Comp.ResistTwitchTime);
        if (_random.Prob(meme.Comp.ResistDropChance))
            _hands.TryDrop(host);

        Tell(ent, "meme-resist");
        Tell(host, "meme-resist-felt");
    }
}

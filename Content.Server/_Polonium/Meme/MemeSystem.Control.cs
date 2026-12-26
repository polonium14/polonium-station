using System.Numerics;
using Content.Server.Singularity.EntitySystems;
using Content.Server.Singularity.Events;
using Content.Shared._Polonium.Interaction;
using Content.Shared._Polonium.Meme;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Eye;
using Content.Shared.FixedPoint;
using Content.Shared.Mindshield.Components;
using Content.Shared.Popups;
using Content.Shared.Revolutionary;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedEyeSystem _eye = default!;

    private void InitializeControl()
    {
        SubscribeLocalEvent<MemeComponent, MemeTakeControlActionEvent>(OnTakeControl);
        SubscribeLocalEvent<MemeComponent, MemeReleaseControlActionEvent>(OnReleaseControl);
        SubscribeLocalEvent<MemeHostComponent, DamageDealtEvent>(OnHostDamaged);
        SubscribeLocalEvent<MemeHostComponent, ContainerGettingInsertedAttemptEvent>(OnHostInserted);
        SubscribeLocalEvent<MemeHostComponent, EntInsertedIntoContainerMessage>(OnHostImplanted);
        SubscribeLocalEvent<MemeHostComponent, AttemptConvertRevolutionaryEvent>(OnHostConverted);
        SubscribeLocalEvent<MemeHostComponent, SuicideAttemptEvent>(OnHostSuicide);
        SubscribeLocalEvent<MemeHostComponent, GetVisMaskEvent>(OnHostGetVisMask);
        SubscribeLocalEvent<MemeCaptiveComponent, GetVisMaskEvent>(OnCaptiveGetVisMask);
        SubscribeLocalEvent<MemeCaptiveComponent, EventHorizonAttemptConsumeEntityEvent>(EventHorizonSystem.PreventConsume);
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

    private void OnHostInserted(Entity<MemeHostComponent> ent, ref ContainerGettingInsertedAttemptEvent args)
    {
        if (HasComp<CryostorageComponent>(args.Container.Owner) && IsDriven(ent, out _))
            args.Cancel();
    }

    /// <summary>
    /// A shield throws the anomaly out at once, so that whatever else it does to the mind reaches the owner's.
    /// </summary>
    private void OnHostImplanted(Entity<MemeHostComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (HasComp<MindShieldImplantComponent>(args.Entity) && IsDriven(ent, out var meme))
            EndControl(meme, "meme-target-shielded");
    }

    private void OnHostConverted(Entity<MemeHostComponent> ent, ref AttemptConvertRevolutionaryEvent args)
    {
        if (IsDriven(ent, out _))
            args.Cancelled = true;
    }

    private void OnHostSuicide(Entity<MemeHostComponent> ent, ref SuicideAttemptEvent args)
    {
        if (!IsDriven(ent, out _))
            return;

        args.Cancelled = true;
        Warn(ent, "meme-control-suicide");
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
            || !_mind.TryGetMind(ent, out var meme, out _)
            || !_mind.TryGetMind(host, out var owner, out _))
            return false;

        var captive = SpawnAttachedTo(ent.Comp.CaptivePrototype, new EntityCoordinates(host, Vector2.Zero));
        Comp<MemeCaptiveComponent>(captive).Host = host;
        _eye.RefreshVisibilityMask(captive);
        _eye.SetTarget(captive, host);
        _metaData.SetEntityName(captive, Name(host));

        comp.ControlDamage = FixedPoint2.Zero;
        comp.Captive = captive;
        comp.CaptiveMind = owner;
        ent.Comp.Controlling = true;
        _eye.RefreshVisibilityMask(host);
        ent.Comp.ControlEnd = _timing.CurTime + ent.Comp.ControlTime;
        ent.Comp.Order = null;
        ent.Comp.BorrowMouth = false;

        _mind.TransferTo(owner, captive);
        // Spells and the like belong to the mind and would come along.
        _actions.RemoveProvidedActions(captive, owner);
        _mind.TransferTo(meme, host);
        _actions.AddAction(host, ref comp.ReleaseActionEntity, comp.ReleaseAction, ent);

        _popup.PopupEntity(Loc.GetString("meme-control-start"), host, host, PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("meme-control-start-host"), captive, captive, PopupType.LargeCaution);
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
        if (!ent.Comp.Controlling || ent.Comp.Host is not { } host)
            return;

        if (ent.Comp.Mind is { } meme && !TerminatingOrDeleted(meme) && !TerminatingOrDeleted(ent))
            _mind.TransferTo(meme, ent);

        ent.Comp.Controlling = false;
        if (!TryComp<MemeHostComponent>(host, out var comp))
            return;

        if (comp.CaptiveMind is { } owner && !TerminatingOrDeleted(owner) && !TerminatingOrDeleted(host))
            _mind.TransferTo(owner, host);

        comp.CaptiveMind = null;
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):meme} released control of {ToPrettyString(host):host}");
        if (TerminatingOrDeleted(host))
            return;

        QueueDel(comp.Captive);
        comp.Captive = null;

        _eye.RefreshVisibilityMask(host);
        _actions.RemoveAction(host, comp.ReleaseActionEntity);
        QueueDel(comp.ReleaseActionEntity);
        comp.ReleaseActionEntity = null;
    }

    private void UpdateControl(Entity<MemeComponent> ent, TimeSpan now)
    {
        if (!ent.Comp.Controlling || ent.Comp.Host is not { } host || !TryComp<MemeHostComponent>(host, out var comp))
            return;

        if (now >= ent.Comp.ControlEnd)
            EndControl(ent, "meme-control-end");
        else if (comp.ControlDamage >= ent.Comp.ControlBreakDamage || _mobState.IsIncapacitated(host))
            EndControl(ent, "meme-control-hit");
        else if (IsMedicated(host))
            EndControl(ent, "meme-silenced");
        else if (IsShielded(host))
            EndControl(ent, "meme-target-shielded");
    }

    private void OnHostDamaged(Entity<MemeHostComponent> ent, ref DamageDealtEvent args)
    {
        if (!IsDriven(ent, out _))
            return;

        // The mind can't be moved while the damage is still being dealt, so the body is handed back on the next update.
        foreach (var amount in args.Damage.DamageDict.Values)
        {
            if (amount > FixedPoint2.Zero)
                ent.Comp.ControlDamage += amount;
        }
    }

    private void OnResist(Entity<MemeCaptiveComponent> ent, ref MemeResistActionEvent args)
    {
        var host = ent.Comp.Host;
        if (args.Handled || !TryComp<MemeHostComponent>(host, out var comp) || !IsDriven((host, comp), out var meme))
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

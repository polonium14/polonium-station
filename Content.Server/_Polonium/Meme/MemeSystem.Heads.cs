using System.Linq;
using System.Numerics;
using Content.Server.Station.Systems;
using Content.Shared._Polonium.Meme;
using Content.Shared.Bed.Cryostorage;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Mindshield;
using Content.Shared.Mobs;
using Content.Shared.Movement.Components;
using Content.Shared.Polymorph;
using Content.Shared.Popups;
using Content.Shared.Roles.Jobs;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private SharedJobSystem _job = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private TransformSystem _transform = default!;

    private static readonly ProtoId<OrganCategoryPrototype> BrainCategory = "Brain";
    private static readonly ProtoId<EmotePrototype> Scream = "Scream";

    private void InitializeHeads()
    {
        SubscribeLocalEvent<MemeComponent, MemeTransferActionEvent>(OnTransfer);
        SubscribeLocalEvent<MemeComponent, MemeJumpMessage>(OnJump);
        SubscribeLocalEvent<MemeComponent, MemeChooseMessage>(OnChoose);

        SubscribeLocalEvent<MemeHostComponent, MobStateChangedEvent>(OnHostMobState);
        SubscribeLocalEvent<MemeHostComponent, EntityTerminatingEvent>(OnHostTerminating);
        SubscribeLocalEvent<MemeHostComponent, EntParentChangedMessage>(OnHostParentChanged);
        SubscribeLocalEvent<MemeHostComponent, PolymorphedEvent>(OnHostPolymorphed);
    }

    #region Who can be entered

    /// <summary>
    /// Whether someone has a mind the anomaly can get into.
    /// </summary>
    public bool CanEnter(Entity<MemeComponent> ent, EntityUid target, out LocId reason)
    {
        if (!IsFree(target, out reason))
            return false;

        if (!IsVictim(ent, target))
            return true;

        reason = "meme-target-victim";
        return false;
    }

    private bool IsFree(EntityUid target, out LocId reason)
    {
        reason = default;
        if (!HasComp<HumanoidProfileComponent>(target) || !HasBrain(target) || !_mind.TryGetMind(target, out _, out _))
            reason = "meme-target-mindless";
        else if (_mobState.IsDead(target))
            reason = "meme-target-dead";
        else if (HasComp<MemeHostComponent>(target))
            reason = "meme-target-taken";
        else if (IsShielded(target))
            reason = "meme-target-shielded";
        else if (IsMedicated(target))
            reason = "meme-target-medicated";
        else
            return true;

        return false;
    }

    private bool HasBrain(EntityUid body)
    {
        return _body.EnumerateOrgans<OrganComponent>(body).Any(organ => organ.Comp1.Category == BrainCategory);
    }

    private bool IsShielded(EntityUid uid)
    {
        _mindShield.GetMindshieldStatus(uid, out var shielded, out _);
        return shielded;
    }

    private List<EntityUid> GetFreeHeads(EntityUid? map)
    {
        var heads = new List<EntityUid>();
        var query = EntityQueryEnumerator<HumanoidProfileComponent, ActorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out _, out var xform))
        {
            if (!_mobState.IsCritical(uid)
                && (_station.GetOwningStation(uid) != null || map != null && xform.MapUid == map)
                && IsFree(uid, out _))
                heads.Add(uid);
        }

        return heads;
    }

    #endregion

    #region Entering and leaving

    /// <summary>
    /// Puts the anomaly into a head without any checks. The new host isn't told.
    /// </summary>
    public bool Enter(Entity<MemeComponent> ent, EntityUid target)
    {
        if (TerminatingOrDeleted(target))
            return false;

        // Not a container, because every client nearby is told what those of a body hold.
        _transform.SetCoordinates(ent, new EntityCoordinates(target, Vector2.Zero));
        EnsureComp<MemeHostComponent>(target).Meme = ent;
        ent.Comp.Host = target;
        ent.Comp.Expelled = false;
        StopChoosing(ent);
        RemComp<InputMoverComponent>(ent);
        // Otherwise one that got in while flying would drift on, away from its host.
        _physics.SetLinearVelocity(ent, Vector2.Zero);
        _eye.SetDrawFov(ent, true);
        RemComp<MemeListenerComponent>(target);

        var trace = EnsureComp<MemeTraceComponent>(target);
        if (trace.Meme != ent.Owner)
        {
            // Another anomaly doesn't take over what this one has left behind.
            SetDepth((target, trace), MemeDepth.None);
            trace.Growth = 0f;
        }

        trace.Meme = ent;
        SyncHost(ent);

        Tell(ent, "meme-enter", ("target", NameOf(target)));
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(ent):meme} entered the head of {ToPrettyString(target):host}");
        UpdateUis(ent);
        return true;
    }

    private void Leave(Entity<MemeComponent> ent, bool tellHost = true)
    {
        ReleaseControl(ent);
        ent.Comp.Order = null;
        ent.Comp.BorrowMouth = false;
        if (ent.Comp.Host is not { } host)
            return;

        ent.Comp.Host = null;
        ent.Comp.Trapped = false;
        if (!TerminatingOrDeleted(ent))
        {
            _transform.AttachToGridOrMap(ent);
            EnsureComp<InputMoverComponent>(ent);
            _eye.SetDrawFov(ent, false);
            SyncHost(ent);
        }

        if (TerminatingOrDeleted(host) || !TryComp<MemeHostComponent>(host, out var comp))
            return;

        var depth = GetDepth(ent, host);
        if (tellHost && comp.Revealed && !_mobState.IsDead(host))
            Inform(host, depth == MemeDepth.None ? "meme-gone" : "meme-gone-trace");

        RemComp<MemeHostComponent>(host);
        if (TryComp<MemeTraceComponent>(host, out var trace) && trace is { Growth: <= 0f, Dose: <= 0f })
            RemComp<MemeTraceComponent>(host);
    }

    /// <summary>
    /// Moves the anomaly from its host into someone else. The abandoned host whispers a phrase in no known language.
    /// </summary>
    public bool Move(Entity<MemeComponent> ent, EntityUid target)
    {
        var old = ent.Comp.Host;
        Leave(ent);
        if (!Enter(ent, target))
            return false;

        if (old is { } host && !TerminatingOrDeleted(host) && !_mobState.IsDead(host))
            Mutter(ent, host);

        return true;
    }

    private void Mutter(Entity<MemeComponent> ent, EntityUid uid)
    {
        SpeakAs(uid, Loc.GetString(_random.Pick(ProtoMan.Index(ent.Comp.TransferPhrases).Values)), InGameICChatType.Whisper, true);
    }

    private void OnTransfer(Entity<MemeComponent> ent, ref MemeTransferActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host || args.Target == host)
            return;

        args.Handled = TryTransfer(ent, args.Target);
    }

    /// <summary>
    /// Steps into someone right next to the host whose mind is open or who already has a trace.
    /// </summary>
    public bool TryTransfer(Entity<MemeComponent> ent, EntityUid target)
    {
        if (ent.Comp.Host is not { } host)
            return false;

        // Checked here and not by the action, which can't say whether it is too far or out of sight.
        LocId reason = default;
        if (!_transform.InRange(host, target, ent.Comp.TransferRange))
            reason = "meme-transfer-far";
        else if (!_examine.InRangeUnOccluded(host, target, ent.Comp.TransferRange))
            reason = "meme-transfer-hidden";

        if (!string.IsNullOrEmpty(reason.Id) || !CanEnter(ent, target, out reason))
        {
            Warn(ent, reason, ("target", NameOf(target)));
            return false;
        }

        var returning = GetDepth(ent, target) != MemeDepth.None;
        if (!returning && !IsOpen(ent, target))
        {
            Warn(ent, "meme-transfer-closed", ("target", NameOf(target)));
            return false;
        }

        var cost = returning ? ent.Comp.ReturnCost : ent.Comp.TransferCost;
        if (!HasAttention(ent, cost) || !Move(ent, target))
            return false;

        AddAttention(ent, -cost);
        return true;
    }

    private void OnJump(Entity<MemeComponent> ent, ref MemeJumpMessage args)
    {
        if (args.Actor == ent.Owner && TryGetEntity(args.Person, out var target))
            TryJump(ent, target.Value);
    }

    /// <summary>
    /// Leaves for someone with a deep trace, however far they are.
    /// </summary>
    public bool TryJump(Entity<MemeComponent> ent, EntityUid target)
    {
        if (ent.Comp.Host == null || ent.Comp.Controlling || ent.Comp.Trapped || _timing.CurTime < ent.Comp.NextJump)
            return false;

        LocId reason = default;
        if (ent.Comp.Silenced)
            reason = "meme-silenced";
        else if (GetDepth(ent, target) != MemeDepth.Deep)
            reason = "meme-jump-shallow";
        else if (CanEnter(ent, target, out reason) && HasAttention(ent, ent.Comp.JumpCost) && Move(ent, target))
        {
            ent.Comp.NextJump = _timing.CurTime + ent.Comp.JumpInterval;
            AddAttention(ent, -ent.Comp.JumpCost);
            return true;
        }

        if (!string.IsNullOrEmpty(reason.Id))
            Warn(ent, reason, ("target", NameOf(target)));

        return false;
    }

    #endregion

    #region Picking a head

    private void PickHead(Entity<MemeComponent> ent, EntityUid target)
    {
        if (!ent.Comp.Expelled)
            TryStart(ent, target);
        else if (!ent.Comp.Choices.Contains(target))
            Warn(ent, "meme-jump-shallow");
        else
            TryChoose(ent, target);
    }

    /// <summary>
    /// Gets a new anomaly into the first head, that of whoever it has clicked on.
    /// </summary>
    public bool TryStart(Entity<MemeComponent> ent, EntityUid target)
    {
        if (ent.Comp.Host != null || ent.Comp.Expelled)
            return false;

        LocId reason;
        if (IsNewcomer(ent, target))
            reason = "meme-target-newcomer";
        else if (IsAbsent(target))
            reason = "meme-target-mindless";
        else if (CanEnter(ent, target, out reason))
            return EnterFirst(ent, target);

        Warn(ent, reason, ("target", NameOf(target)));
        return false;
    }

    private bool EnterFirst(Entity<MemeComponent> ent, EntityUid target)
    {
        if (!Enter(ent, target))
            return false;

        Grow(ent, ent.Comp.LightThreshold);
        return true;
    }

    private bool IsNewcomer(Entity<MemeComponent> ent, EntityUid target)
    {
        return _mind.TryGetMind(target, out var mind, out _)
               && _job.MindTryGetJobId(mind, out var job)
               && job is { } id
               && ent.Comp.FirstHostBlacklist.Contains(id);
    }

    private void UpdateFirstChoice(Entity<MemeComponent> ent, TimeSpan now)
    {
        // Not at once, because the greetings at the start of a round would push it out of the chat.
        if (!ent.Comp.ChoiceAsked)
        {
            ent.Comp.ChoiceAsked = true;
            ent.Comp.NextChoiceReminder = now;
            Inform(ent, "meme-first-host");
        }

        if (now >= ent.Comp.ChoiceEnd)
        {
            TryEnterRandomHead(ent, true);
            return;
        }

        if (now < ent.Comp.NextChoiceReminder)
            return;

        ent.Comp.NextChoiceReminder = now + ent.Comp.FirstChoiceReminder;
        Tell(ent, "meme-first-host-reminder", ("seconds", Math.Ceiling((ent.Comp.ChoiceEnd - now).TotalSeconds)));
    }

    private void OfferChoice(Entity<MemeComponent> ent, List<EntityUid> heads, TimeSpan time)
    {
        ent.Comp.Choices = heads;
        ent.Comp.ChoiceEnd = _timing.CurTime + time;
    }

    private void StopChoosing(Entity<MemeComponent> ent)
    {
        ent.Comp.Choices = [];
        _ui.CloseUi(ent.Owner, MemeUiKey.Choice);
    }

    private MemeChoiceState GetChoiceState(Entity<MemeComponent> ent)
    {
        var choices = new List<MemeChoice>();
        foreach (var head in ent.Comp.Choices)
        {
            if (TerminatingOrDeleted(head))
                continue;

            var job = _mind.TryGetMind(head, out var mind, out _) ? _job.MindTryGetJobName(mind) : null;
            choices.Add(new MemeChoice(GetNetEntity(head), Name(head), job));
        }

        return new MemeChoiceState(choices, ent.Comp.ChoiceEnd);
    }

    private void OnChoose(Entity<MemeComponent> ent, ref MemeChooseMessage args)
    {
        if (args.Actor == ent.Owner && TryGetEntity(args.Head, out var head))
            TryChoose(ent, head.Value);
    }

    public bool TryChoose(Entity<MemeComponent> ent, EntityUid head)
    {
        if (ent.Comp.Host != null || !ent.Comp.Choices.Contains(head))
            return false;

        if (CanEnter(ent, head, out var reason))
            return Enter(ent, head);

        Warn(ent, reason, ("target", NameOf(head)));
        return false;
    }

    private bool UpdateHead(Entity<MemeComponent> ent, TimeSpan now)
    {
        if (ent.Comp.Host is { } host)
        {
            var silenced = IsMedicated(host);
            if (ent.Comp.Silenced != silenced)
            {
                ent.Comp.Silenced = silenced;
                Dirty(ent);
                if (silenced)
                    ent.Comp.Order = null;

                Tell(ent, silenced ? "meme-silenced" : "meme-heard-again");
            }

            return UpdateHostAbsence(ent, host, now);
        }

        if (!IsPlayed(ent))
            return false;

        if (!ent.Comp.Expelled)
        {
            UpdateFirstChoice(ent, now);
            return ent.Comp.Host != null;
        }

        ent.Comp.Choices.RemoveAll(head => TerminatingOrDeleted(head) || !CanEnter(ent, head, out _));
        if (now < ent.Comp.ChoiceEnd && ent.Comp.Choices.Count > 0)
        {
            // Opened here and not at once, because the anomaly itself may be new to its player's client.
            // There is no other way to choose, so a closed window comes back.
            _ui.TryOpenUi(ent.Owner, MemeUiKey.Choice, ent.Owner);
            UpdateUis(ent);
            return false;
        }

        if (ent.Comp.Choices.Count > 0)
            return Enter(ent, _random.Pick(ent.Comp.Choices));

        Die(ent);
        return false;
    }

    private bool TryEnterRandomHead(Entity<MemeComponent> ent, bool first = false)
    {
        // A former host may have been on a shuttle, which belongs to no station.
        var heads = GetFreeHeads(first ? null : Transform(ent).MapUid);
        heads.RemoveAll(head => IsVictim(ent, head) || first && IsNewcomer(ent, head));
        if (heads.Count == 0)
            return false;

        var head = _random.Pick(heads);
        return first ? EnterFirst(ent, head) : Enter(ent, head);
    }

    #endregion

    #region Losing the host

    private void OnHostMobState(Entity<MemeHostComponent> ent, ref MobStateChangedEvent args)
    {
        if (!TryGetMeme(ent, out var meme))
            return;

        if (args.NewMobState == MobState.Dead)
            Expel(meme);
        else if (meme.Comp.Trapped)
            Free(meme);
    }

    private void OnHostTerminating(Entity<MemeHostComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!TryGetMeme(ent, out var meme))
            return;

        // There is no way out of a brain without a body, not even to those it has taken root in.
        if (meme.Comp.Trapped)
            Die(meme);
        else
            Expel(meme);
    }

    private void OnHostParentChanged(Entity<MemeHostComponent> ent, ref EntParentChangedMessage args)
    {
        if (!HasComp<CryostorageContainedComponent>(ent) || !Paused(ent) || !TryGetMeme(ent, out var meme))
            return;

        var pod = args.OldParent;
        Abandon(meme, pod);
    }

    private void OnHostPolymorphed(Entity<MemeHostComponent> ent, ref PolymorphedEvent args)
    {
        if (!TryGetMeme(ent, out var meme))
            return;

        var owner = _takeover.GetOwner(ent);
        ReleaseControl(meme);
        if (owner is { } mind)
            _mind.TransferTo(mind, args.NewEntity);

        Leave(meme, false);
        if (!CanEnter(meme, args.NewEntity, out _) || !Enter(meme, args.NewEntity))
            Abandon(meme, args.NewEntity);
    }

    private bool UpdateHostAbsence(Entity<MemeComponent> ent, EntityUid host, TimeSpan now)
    {
        if (!TryComp<MemeHostComponent>(host, out var comp) || ent.Comp.Controlling || ent.Comp.Trapped || !IsAbsent(host))
        {
            if (comp != null)
                comp.AbsentSince = null;

            return true;
        }

        comp.AbsentSince ??= now;
        if (now < comp.AbsentSince + ent.Comp.HostAbsenceTime)
            return true;

        Abandon(ent, null);
        return ent.Comp.Host != null;
    }

    private void Abandon(Entity<MemeComponent> ent, EntityUid? pod)
    {
        Leave(ent);
        if (pod is { } place && !TerminatingOrDeleted(place))
            _transform.SetCoordinates(ent, Transform(place).Coordinates);

        if (!TryEnterRandomHead(ent))
            Expel(ent);
    }

    /// <summary>
    /// Drives the anomaly out of its host. It has nothing left but the people with a deep trace, and without them it dies.
    /// </summary>
    public void Expel(Entity<MemeComponent> ent)
    {
        var host = ent.Comp.Host;
        var refuges = new List<EntityUid>();
        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            if (uid != host && trace.Depth == MemeDepth.Deep && trace.Meme == ent.Owner && CanEnter(ent, uid, out _))
                refuges.Add(uid);
        }

        Leave(ent, refuges.Count > 0);
        ent.Comp.Expelled = true;
        AddAttention(ent, -ent.Comp.Attention);
        if (host is { } old && !TerminatingOrDeleted(old) && !_mobState.IsDead(old))
            Mutter(ent, old);

        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(ent):meme} was driven out of {ToPrettyString(host):host}, heads left to go to: {refuges.Count}");
        switch (refuges.Count)
        {
            case 0:
                Die(ent, host);
                break;
            case 1:
                Enter(ent, refuges[0]);
                break;
            default:
                OfferChoice(ent, refuges, ent.Comp.RefugeTime);
                break;
        }
    }

    /// <summary>
    /// The end of the anomaly. Everyone it has touched feels it at once, so the station learns who they were.
    /// </summary>
    public void Die(Entity<MemeComponent> ent, EntityUid? lastHost = null)
    {
        var touched = new HashSet<EntityUid>();
        if ((ent.Comp.Host ?? lastHost) is { } host)
            touched.Add(host);

        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            if (trace.Meme == ent.Owner && trace.Depth != MemeDepth.None)
                touched.Add(uid);
        }

        Leave(ent, false);
        foreach (var uid in touched)
        {
            if (TerminatingOrDeleted(uid) || _mobState.IsDead(uid))
                continue;

            Inform(GetEar(uid), "meme-death");
            if (HasComp<BrainComponent>(uid))
                continue;

            _chat.TryEmoteWithChat(uid, Scream, ignoreActionBlocker: true);
            _stun.TryUpdateParalyzeDuration(uid, ent.Comp.DeathStunTime);
        }

        ForgetEveryone(ent);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(ent):meme} died, people touched by it: {touched.Count}");
        _chatManager.SendAdminAlert(Loc.GetString("meme-admin-death", ("count", touched.Count)));
        Inform(ent, "meme-death-self");
        QueueDel(ent);
    }

    private bool TryGetMeme(Entity<MemeHostComponent> host, out Entity<MemeComponent> meme)
    {
        if (TryComp<MemeComponent>(host.Comp.Meme, out var comp) && !TerminatingOrDeleted(host.Comp.Meme))
        {
            meme = (host.Comp.Meme, comp);
            return true;
        }

        meme = default;
        return false;
    }

    #endregion
}

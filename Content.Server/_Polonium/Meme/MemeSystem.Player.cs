using Content.Server.Ghost;
using Content.Server.Ghost.Roles.Components;
using Content.Server.Objectives.Components;
using Content.Shared._Polonium.Meme;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Ghost.Systems;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private MemeRuleSystem _rule = default!;

    private void InitializePlayer()
    {
        SubscribeLocalEvent<MemeComponent, MindAddedMessage>(OnMindAdded);
        SubscribeLocalEvent<MemeComponent, MindRemovedMessage>(OnMindRemoved);
        SubscribeLocalEvent<MemeCaptiveComponent, GhostAttemptEvent>(OnCaptiveGhostAttempt);
        SubscribeLocalEvent<GhostAttemptHandleEvent>(OnGhostAttempt);
        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
    }

    #region Who plays it

    private void OnMindAdded(Entity<MemeComponent> ent, ref MindAddedMessage args)
    {
        if (ent.Comp.Controlling)
            return;

        if (ent.Comp.Mind is { } previous && previous != args.Mind.Owner && !TerminatingOrDeleted(previous))
        {
            _mind.CopyObjectives(previous, args.Mind.Owner);
            _rule.AddHeir(previous, args.Mind.Owner, Name(ent));
        }

        ent.Comp.Mind = args.Mind;
        ent.Comp.Minds.Add(args.Mind);
        ent.Comp.AbsentSince = null;
        ent.Comp.AbandonedUntil = null;
        RemCompDeferred<GhostTakeoverAvailableComponent>(ent);
        RemCompDeferred<GhostRoleComponent>(ent);

        if (ent.Comp is { Host: null, Expelled: false })
        {
            ent.Comp.ChoiceEnd = _timing.CurTime + ent.Comp.FirstChoiceTime;
            ent.Comp.ChoiceWarned = false;
        }
    }

    private void OnMindRemoved(Entity<MemeComponent> ent, ref MindRemovedMessage args)
    {
        if (!ent.Comp.Controlling && !TerminatingOrDeleted(ent) && !EntityManager.IsQueuedForDeletion(ent))
            OfferToGhosts(ent);
    }

    /// <summary>
    /// A thought has no body to come back to. Whoever stops playing it leaves it for good, also from inside a host.
    /// </summary>
    private void OnGhostAttempt(GhostAttemptHandleEvent args)
    {
        if (args.Handled || args.Mind.OwnedEntity is not { } body)
            return;

        Entity<MemeComponent> ent;
        if (TryComp<MemeComponent>(body, out var comp))
            ent = (body, comp);
        else if (!TryComp<MemeHostComponent>(body, out var host) || !TryGetMeme((body, host), out ent) || !ent.Comp.Controlling)
            return;

        ReleaseControl(ent);
        args.Handled = true;
        args.Result = _mind.TryGetMind(ent, out var mind, out _) && _ghost.SpawnGhost(mind, ent) != null;
    }

    private void OnCaptiveGhostAttempt(Entity<MemeCaptiveComponent> ent, ref GhostAttemptEvent args)
    {
        args.Cancelled = true;
        Tell(ent, "meme-captive-stay");
    }

    /// <summary>
    /// The summary of the round looks at minds and their bodies, so everyone has to be in their own.
    /// </summary>
    private void OnRunLevelChanged(GameRunLevelChangedEvent args)
    {
        if (args.New != GameRunLevel.PostRound)
            return;

        var query = AllEntityQuery<MemeComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            ReleaseControl((uid, comp));
        }
    }

    public bool HasPlayed(Entity<MemeComponent> ent, EntityUid mind)
    {
        return ent.Comp.Minds.Contains(mind);
    }

    private bool IsPlayed(Entity<MemeComponent> ent)
    {
        if (!ent.Comp.Controlling)
            return !IsAbsent(ent);

        return CompOrNull<MindComponent>(ent.Comp.Mind)?.UserId is not { } user || _player.TryGetSessionById(user, out _);
    }

    private bool UpdatePlayer(Entity<MemeComponent> ent, TimeSpan now)
    {
        if (ent.Comp.AbandonedUntil is { } end)
        {
            if (now < end)
                return true;

            Die(ent);
            return false;
        }

        // One that an admin has put on the map waits for its first player as long as it takes.
        if (ent.Comp.Mind == null || IsPlayed(ent))
        {
            ent.Comp.AbsentSince = null;
            return true;
        }

        ent.Comp.AbsentSince ??= now;
        if (now >= ent.Comp.AbsentSince + ent.Comp.PlayerAbsenceTime)
            OfferToGhosts(ent);

        return true;
    }

    private void OfferToGhosts(Entity<MemeComponent> ent)
    {
        if (ent.Comp.AbandonedUntil != null)
            return;

        ent.Comp.AbandonedUntil = _timing.CurTime + ent.Comp.AbandonedTime;
        ReleaseControl(ent);
        if (_mind.TryGetMind(ent, out var mind, out _))
            _mind.TransferTo(mind, null);

        EntityManager.AddComponents(ent, ent.Comp.AbandonedComponents);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):meme} lost its player, the role is offered to ghosts");
    }

    #endregion

    #region Goals

    /// <summary>
    /// The goals wait for the first host, because the game must not tell the anomaly to kill them.
    /// </summary>
    private void TryGiveObjectives(Entity<MemeComponent> ent)
    {
        if (ent.Comp.ObjectivesGiven || ent.Comp.Host == null || !TryComp<MindComponent>(ent.Comp.Mind, out var mind))
            return;

        ent.Comp.ObjectivesGiven = true;
        var mindId = ent.Comp.Mind.Value;
        foreach (var objective in ent.Comp.Objectives)
        {
            _mind.TryAddObjective(mindId, mind, objective);
        }

        if (ent.Comp.KillObjective is { } kill)
        {
            for (var i = 0; i < ByPlayers(ent.Comp.KillsByPlayers); i++)
            {
                _mind.TryAddObjective(mindId, mind, kill);
            }
        }

        // The item of an objective may not exist on this station.
        var steal = new List<EntProtoId>(ent.Comp.StealObjectives);
        while (steal.Count > 0 && !_mind.TryAddObjective(mindId, mind, _random.PickAndTake(steal)))
        {
        }

        Inform(ent, "meme-objectives");
    }

    public void InformTarget(Entity<MemeComponent> ent, bool found)
    {
        Inform(ent, found ? "meme-target-changed" : "meme-target-lost");
    }

    /// <summary>
    /// Value of the highest number of players that has been reached.
    /// </summary>
    public int ByPlayers(SortedDictionary<int, int> values)
    {
        var value = 0;
        foreach (var (players, amount) in values)
        {
            if (_player.PlayerCount >= players)
                value = amount;
        }

        return value;
    }

    /// <summary>
    /// People the anomaly was told to kill are closed to it, or it would walk them out of an airlock itself.
    /// </summary>
    private bool IsVictim(Entity<MemeComponent> ent, EntityUid target)
    {
        if (!TryComp<MindComponent>(ent.Comp.Mind, out var mind) || !_mind.TryGetMind(target, out var targetMind, out _))
            return false;

        foreach (var objective in mind.Objectives)
        {
            if (HasComp<KillPersonConditionComponent>(objective)
                && CompOrNull<TargetObjectiveComponent>(objective)?.Target == targetMind)
                return true;
        }

        return false;
    }

    #endregion
}

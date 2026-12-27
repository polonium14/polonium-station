using System.Numerics;
using Content.Shared._Polonium.Meme;
using Content.Shared.Body.Components;
using Content.Shared.Database;
using Content.Shared.Mind;
using Content.Shared.Mind.Components;
using Content.Shared.Roles;

namespace Content.Server._Polonium.Meme;

public sealed partial class MemeSystem
{
    [Dependency] private SharedRoleSystem _role = default!;

    private void InitializeTraces()
    {
        SubscribeLocalEvent<MemeComponent, MemeRootActionEvent>(OnRoot);
        SubscribeLocalEvent<MemeTraceComponent, MindAddedMessage>(OnTraceMindAdded);
        SubscribeLocalEvent<MemeTraceComponent, BeforeMindRemovedMessage>(OnTraceMindRemoved);
    }

    public MemeDepth GetDepth(Entity<MemeComponent> ent, EntityUid uid)
    {
        return CompOrNull<MemeTraceComponent>(uid) is { } trace && trace.Meme == ent.Owner ? trace.Depth : MemeDepth.None;
    }

    private void Answered(Entity<MemeComponent> ent, Entity<MemeHostComponent> host, TimeSpan window)
    {
        var now = _timing.CurTime;
        if (host.Comp.LastVoice is not { } voice
            || now > voice + window
            || !TryComp<MemeTraceComponent>(host, out var trace)
            || now < trace.NextReply)
            return;

        trace.NextReply = now + ent.Comp.ReplyInterval;
        Grow(ent, ent.Comp.ReplyGrowth, "meme-growth-reply");
    }

    private void OnRoot(Entity<MemeComponent> ent, ref MemeRootActionEvent args)
    {
        if (args.Handled || ent.Comp.Host is not { } host)
            return;

        if (ent.Comp.HostDepth == MemeDepth.Deep)
        {
            Warn(ent, "meme-root-deep");
            return;
        }

        if (!IsAttentive(host))
        {
            Warn(ent, IsShielded(host) ? "meme-target-shielded" : "meme-root-unconscious");
            return;
        }

        args.Handled = true;
        Grow(ent, ent.Comp.RootGrowth, "meme-growth-root");
        _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(ent):meme} deepened its trace in {ToPrettyString(host):host}");
    }

    /// <summary>
    /// Deepens the trace in the current host, unless a mindshield stops it.
    /// </summary>
    public bool Grow(Entity<MemeComponent> ent, float amount, LocId? report = null)
    {
        if (ent.Comp.Host is not { } host || IsShielded(host) || !TryComp<MemeTraceComponent>(host, out var trace))
            return false;

        var before = trace.Growth;
        trace.Growth = Math.Min(trace.Growth + amount, ent.Comp.DeepThreshold);
        var depth = trace.Growth >= ent.Comp.DeepThreshold ? MemeDepth.Deep
            : trace.Growth >= ent.Comp.LightThreshold ? MemeDepth.Light
            : MemeDepth.None;

        if (depth > trace.Depth)
        {
            SetDepth((host, trace), depth);
            if (depth == MemeDepth.Deep)
                PlayTo(host, ent.Comp.DeepSound);

            // In the chat, because it stays there and the popup is taken by what raised the trace.
            Inform(ent, depth == MemeDepth.Deep ? "meme-stage-deep" : "meme-stage-light", ("target", NameOf(host)));

            _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(ent):meme} left a trace in {ToPrettyString(host):host}: {depth}");
        }

        SyncHost(ent);
        UpdateUis(ent);

        if (report is not { } message || trace.Growth <= before)
            return false;

        Tell(ent, message,
            ("target", NameOf(host)),
            ("amount", (int) (trace.Growth - before)),
            ("total", (int) trace.Growth),
            ("max", (int) ent.Comp.DeepThreshold));
        return true;
    }

    private void SetDepth(Entity<MemeTraceComponent> ent, MemeDepth depth)
    {
        var old = ent.Comp.Depth;
        if (old == depth)
            return;

        ent.Comp.Depth = depth;
        if (HasComp<BrainComponent>(ent) || !_mind.TryGetMind(ent, out var mindId, out var mind))
            return;

        if (depth == MemeDepth.Deep)
        {
            AddDeepRole(ent, (mindId, mind));
            Inform(ent, "meme-free-agent");
        }
        else if (old == MemeDepth.Deep)
        {
            RemoveDeepRole(ent, (mindId, mind));
            Inform(ent, "meme-free-agent-end");
        }
    }

    #region Free agents

    private void AddDeepRole(Entity<MemeTraceComponent> ent, Entity<MindComponent> mind)
    {
        if (TryComp<MemeComponent>(ent.Comp.Meme, out var meme))
            _role.MindAddRole(mind, meme.DeepTraceRole, mind, true);
    }

    private void RemoveDeepRole(Entity<MemeTraceComponent> ent, Entity<MindComponent> mind)
    {
        if (TryComp<MemeComponent>(ent.Comp.Meme, out var meme))
            _role.MindRemoveRole((mind.Owner, mind.Comp), meme.DeepTraceRole.Id);
    }

    /// <summary>
    /// The trace stays in the body, so a mind that comes back to it is a free agent again and a clone isn't one.
    /// In a brain without a body it sleeps, and while someone else moves the body nothing changes.
    /// </summary>
    private void OnTraceMindAdded(Entity<MemeTraceComponent> ent, ref MindAddedMessage args)
    {
        if (IsAgent(ent, args.Mind))
            AddDeepRole(ent, args.Mind);
    }

    private void OnTraceMindRemoved(Entity<MemeTraceComponent> ent, ref BeforeMindRemovedMessage args)
    {
        if (IsAgent(ent, args.Mind))
            RemoveDeepRole(ent, args.Mind);
    }

    private bool IsAgent(Entity<MemeTraceComponent> ent, EntityUid mind)
    {
        return ent.Comp.Depth == MemeDepth.Deep && !HasComp<BrainComponent>(ent) && !IsMemeMind(ent, mind) && _takeover.GetOwner(ent) == null;
    }

    private bool IsMemeMind(Entity<MemeTraceComponent> ent, EntityUid mind)
    {
        return CompOrNull<MemeComponent>(ent.Comp.Meme)?.Mind == mind;
    }

    #endregion

    #region What the host knows

    private void Reveal(EntityUid host)
    {
        if (TryComp<MemeHostComponent>(host, out var comp))
            comp.Revealed = true;
    }

    private void SyncHost(Entity<MemeComponent> ent)
    {
        var trace = CompOrNull<MemeTraceComponent>(ent.Comp.Host);
        ent.Comp.HostGrowth = trace?.Growth ?? 0f;
        ent.Comp.HostDepth = trace?.Depth ?? MemeDepth.None;
        ent.Comp.HostNextReply = trace?.NextReply ?? TimeSpan.Zero;
        ent.Comp.HostNextGift = trace?.NextGift ?? TimeSpan.Zero;
        ent.Comp.Silenced = ent.Comp.Host is { } head && IsMedicated(head);
        Dirty(ent);

        if (trace == null)
            _alerts.ClearAlert(ent.Owner, ent.Comp.TraceAlert);
        else
            _alerts.ShowAlert(ent.Owner, ent.Comp.TraceAlert);
    }

    #endregion

    private void Cure(Entity<MemeTraceComponent> ent)
    {
        SetDepth(ent, MemeDepth.None);
        ent.Comp.Growth = 0f;
        if (TryComp<MemeComponent>(ent.Comp.Meme, out var meme) && meme.Host == ent.Owner)
            SyncHost((ent.Comp.Meme, meme));
    }

    private void ForgetEveryone(Entity<MemeComponent> ent)
    {
        // People in cryosleep are paused.
        var traces = AllEntityQuery<MemeTraceComponent>();
        while (traces.MoveNext(out var uid, out var trace))
        {
            if (trace.Meme != ent.Owner)
                continue;

            SetDepth((uid, trace), MemeDepth.None);
            RemCompDeferred<MemeTraceComponent>(uid);
        }

        var listeners = AllEntityQuery<MemeListenerComponent>();
        while (listeners.MoveNext(out var uid, out var listener))
        {
            if (listener.Meme == ent.Owner)
                RemCompDeferred<MemeListenerComponent>(uid);
        }
    }

    /// <summary>
    /// Where someone is as seen from the anomaly, which the radar shows only for those with a deep trace.
    /// </summary>
    private Vector2? RadarOffset(Entity<MemeComponent> ent, EntityUid uid, MemeDepth depth)
    {
        // Whoever has the body it took over gets the state of its windows too.
        if (depth != MemeDepth.Deep || ent.Comp.Controlling)
            return null;

        var from = _transform.GetMapCoordinates(ent.Owner);
        var to = _transform.GetMapCoordinates(uid);
        if (from.MapId != to.MapId)
            return null;

        var offset = to.Position - from.Position;
        return new Vector2(MathF.Round(offset.X), MathF.Round(offset.Y));
    }

    private MemePeopleState GetPeopleState(Entity<MemeComponent> ent)
    {
        var people = new List<MemePerson>();
        var traced = new HashSet<EntityUid>();
        var query = EntityQueryEnumerator<MemeTraceComponent>();
        while (query.MoveNext(out var uid, out var trace))
        {
            var current = uid == ent.Comp.Host;
            if (trace.Meme != ent.Owner || !current && trace.Growth <= 0f)
                continue;

            traced.Add(uid);
            people.Add(new MemePerson(GetNetEntity(uid), Name(uid), trace.Depth, GetState(uid), current, RadarOffset(ent, uid, trace.Depth), GetHeard(ent, uid)));
        }

        // Those who have only heard its phrases have no trace yet.
        var listeners = EntityQueryEnumerator<MemeListenerComponent>();
        while (listeners.MoveNext(out var uid, out var listener))
        {
            if (listener.Meme == ent.Owner && !traced.Contains(uid))
                people.Add(new MemePerson(GetNetEntity(uid), Name(uid), MemeDepth.None, GetState(uid), false, null, listener.Heard));
        }

        people.Sort(ComparePeople);

        return new MemePeopleState(people,
            ent.Comp.Attention,
            ent.Comp.JumpCost,
            ent.Comp.NextJump,
            ent.Comp.Silenced,
            ent.Comp.PhrasesToOpen);
    }

    /// <summary>
    /// The host comes first, then those taken the furthest.
    /// </summary>
    private static int ComparePeople(MemePerson a, MemePerson b)
    {
        if (a.Current != b.Current)
            return b.Current.CompareTo(a.Current);

        if (a.Depth != b.Depth)
            return b.Depth.CompareTo(a.Depth);

        if (a.Heard != b.Heard)
            return b.Heard.CompareTo(a.Heard);

        return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
    }
}

using System.Numerics;
using Content.Server._Polonium.Body;
using Content.Shared._Polonium.Meme;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Silicons.Borgs.Components;
using Robust.Shared.Map;

namespace Content.Server._Polonium.Meme;

/// <summary>
/// A thought lives in the brain. Whoever takes the brain out takes the trace along, and the anomaly too if it is inside.
/// </summary>
public sealed partial class MemeSystem
{
    private void InitializeBrain()
    {
        SubscribeLocalEvent<MemeTraceComponent, OrganRemovedFromEvent>(OnBrainTaken, before: [typeof(CirculationSystem)]);
        // The mind has to find the trace already in the body.
        SubscribeLocalEvent<MemeTraceComponent, OrganGotInsertedEvent>(OnBrainInserted, before: [typeof(BrainSystem)]);
    }

    /// <summary>
    /// Comes before the mind leaves the body and before <see cref="CirculationSystem"/> kills it.
    /// </summary>
    private void OnBrainTaken(Entity<MemeTraceComponent> ent, ref OrganRemovedFromEvent args)
    {
        var brain = args.Organ;
        if (!HasComp<BrainComponent>(brain) || TerminatingOrDeleted(brain) || TerminatingOrDeleted(ent))
            return;

        var inside = TryGetInside(ent, out var host, out var meme);
        if (inside)
            ReleaseControl(meme);

        if (ent.Comp.Depth == MemeDepth.Deep && _mind.TryGetMind(ent, out var mindId, out var mind))
        {
            RemoveDeepRole(ent, (mindId, mind));
            Inform(ent, "meme-free-agent-sleep");
        }

        MoveTrace(ent, brain);
        if (!inside)
            return;

        MoveHost(meme, host, brain);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"{ToPrettyString(meme):meme} is trapped in the brain of {ToPrettyString(ent):host}");
        if (meme.Comp.Trapped)
            return;

        meme.Comp.Trapped = true;
        meme.Comp.Order = null;
        meme.Comp.BorrowMouth = false;
        _ui.CloseUis(meme.Owner);
        SyncHost(meme);
        Inform(meme, "meme-trap");
        _chatManager.SendAdminAlert(Loc.GetString("meme-admin-trap", ("target", Name(ent))));
    }

    private void OnBrainInserted(Entity<MemeTraceComponent> ent, ref OrganGotInsertedEvent args)
    {
        var body = args.Target;
        if (!HasComp<BrainComponent>(ent) || !HasComp<HumanoidProfileComponent>(body) || TerminatingOrDeleted(body))
            return;

        var inside = TryGetInside(ent, out var host, out var meme);
        MoveTrace(ent, body);
        if (!inside)
            return;

        MoveHost(meme, host, body);
        SyncHost(meme);
        if (!_mobState.IsDead(body))
            Free(meme);
    }

    private bool TryGetInside(EntityUid uid, out Entity<MemeHostComponent> host, out Entity<MemeComponent> meme)
    {
        host = default;
        meme = default;
        if (!TryComp<MemeHostComponent>(uid, out var comp))
            return false;

        host = (uid, comp);
        return TryGetMeme(host, out meme);
    }

    private void Free(Entity<MemeComponent> ent)
    {
        ent.Comp.Trapped = false;
        Dirty(ent);
        Inform(ent, "meme-trap-end");
    }

    private void MoveTrace(Entity<MemeTraceComponent> from, EntityUid to)
    {
        var trace = EnsureComp<MemeTraceComponent>(to);
        trace.Meme = from.Comp.Meme;
        trace.Growth = from.Comp.Growth;
        trace.Depth = from.Comp.Depth;
        trace.NextReply = from.Comp.NextReply;
        trace.NextGift = from.Comp.NextGift;
        trace.NextOffer = from.Comp.NextOffer;
        trace.Dose = from.Comp.Dose;
        trace.Suspect = from.Comp.Suspect;
        RemComp<MemeTraceComponent>(from);
    }

    private void MoveHost(Entity<MemeComponent> ent, Entity<MemeHostComponent> from, EntityUid to)
    {
        var host = EnsureComp<MemeHostComponent>(to);
        host.Meme = ent;
        host.Revealed = from.Comp.Revealed;
        host.LastVoice = from.Comp.LastVoice;
        RemComp<MemeHostComponent>(from);

        ent.Comp.Host = to;
        _transform.SetCoordinates(ent, new EntityCoordinates(to, Vector2.Zero));
    }

    /// <summary>
    /// Who hears what is said to this head. The mind of a brain sits in the severed head, the interface or the cyborg around it.
    /// </summary>
    public EntityUid GetEar(EntityUid uid)
    {
        if (!HasComp<BrainComponent>(uid))
            return uid;

        if (CompOrNull<OrganComponent>(uid)?.Body is { } head && HasMind(head))
            return head;

        var ear = uid;
        while (!HasMind(ear))
        {
            ear = Transform(ear).ParentUid;
            if (!HasComp<MMIComponent>(ear) && !HasComp<BorgChassisComponent>(ear))
                return uid;
        }

        return ear;
    }
}

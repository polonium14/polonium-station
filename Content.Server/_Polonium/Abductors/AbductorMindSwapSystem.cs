using Content.Shared._Polonium.Abductors;
using Content.Shared.Administration.Logs;
using Content.Shared.Antag;
using Content.Shared.Database;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Abductors;

public sealed partial class AbductorMindSwapSystem : EntitySystem
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ReturnStun = TimeSpan.FromSeconds(3);
    private static readonly Color BriefingColor = Color.FromHex("#ff0099");
    private static readonly ProtoId<AbductorCuratorLinePrototype> IntactLine = "AbductorCuratorSwapIntact";
    private static readonly ProtoId<AbductorCuratorLinePrototype> LostLine = "AbductorCuratorSwapLost";

    [Dependency] private AbductorGlandSystem _glands = default!;
    [Dependency] private AbductorShipSystem _ship = default!;
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private readonly List<EntityUid> _due = new();
    private TimeSpan _nextCheck;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextCheck)
            return;

        _nextCheck = now + CheckInterval;

        _due.Clear();
        var query = EntityQueryEnumerator<AbductorMindSwapComponent>();
        while (query.MoveNext(out var uid, out var swap))
        {
            if (now >= swap.EndsAt)
                _due.Add(uid);
        }

        foreach (var uid in _due)
        {
            // Ending one side of a pair ends the other as well.
            if (TryComp<AbductorMindSwapComponent>(uid, out var swap))
                End((uid, swap));
        }
    }

    /// <summary>
    /// Whether this specimen can take part in a swap: alive, played by someone, carrying a working gland
    /// and not swapped already.
    /// </summary>
    public bool CanSwap(EntityUid specimen)
    {
        return !HasComp<AbductorMindSwapComponent>(specimen)
            && HasComp<ActorComponent>(specimen)
            && !_mobState.IsDead(specimen)
            && _glands.HasAwakeGland(specimen);
    }

    /// <summary>
    /// Puts each specimen's mind into the other one's body until the time runs out.
    /// </summary>
    public bool Swap(EntityUid ship, EntityUid first, EntityUid second, TimeSpan duration)
    {
        if (first == second
            || HasComp<AbductorMindSwapComponent>(first)
            || HasComp<AbductorMindSwapComponent>(second)
            || !_mind.TryGetMind(first, out var firstMind, out _)
            || !_mind.TryGetMind(second, out var secondMind, out _))
        {
            return false;
        }

        // A body can hold one mind, so the second one has to step out before the first moves in.
        _mind.TransferTo(secondMind, null, createGhost: false);
        _mind.TransferTo(firstMind, second);
        _mind.TransferTo(secondMind, first);

        var endsAt = _timing.CurTime + duration;
        Track(first, second, firstMind, ship, endsAt);
        Track(second, first, secondMind, ship, endsAt);

        var briefing = Loc.GetString("abductor-swap-briefing", ("minutes", (int) Math.Ceiling(duration.TotalMinutes)));
        _antag.SendBriefing(first, briefing, BriefingColor, null);
        _antag.SendBriefing(second, briefing, BriefingColor, null);
        _adminLog.Add(LogType.Mind, LogImpact.High, $"Abductors swapped the minds of {ToPrettyString(first):first} and {ToPrettyString(second):second} for {duration.TotalSeconds:0} seconds");
        return true;
    }

    private void Track(EntityUid body, EntityUid partner, EntityUid ownMind, EntityUid ship, TimeSpan endsAt)
    {
        var swap = EnsureComp<AbductorMindSwapComponent>(body);
        swap.Partner = partner;
        swap.OwnMind = ownMind;
        swap.Ship = ship;
        swap.EndsAt = endsAt;
    }

    private void End(Entity<AbductorMindSwapComponent> ent)
    {
        var partner = ent.Comp.Partner;
        var ownMind = ent.Comp.OwnMind;
        var ship = ent.Comp.Ship;
        EntityUid? partnerMind = TryComp<AbductorMindSwapComponent>(partner, out var partnerSwap) && partnerSwap.Partner == ent.Owner
            ? partnerSwap.OwnMind
            : null;

        RemComp<AbductorMindSwapComponent>(ent);
        if (partnerMind != null)
            RemComp<AbductorMindSwapComponent>(partner);

        var ownReturns = Returns(ownMind, ent, partner);
        var partnerReturns = partnerMind is { } other && Returns(other, partner, ent);

        if (ownReturns)
            StepOut(ownMind, partner);

        if (partnerReturns)
            StepOut(partnerMind!.Value, ent);

        if (ownReturns)
            ComeBack(ownMind, ent);

        if (partnerReturns)
            ComeBack(partnerMind!.Value, partner);

        var intact = ownReturns && partnerReturns && !_mobState.IsDead(ent) && !_mobState.IsDead(partner);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"The abductor mind swap of {ToPrettyString(ent):first} and {ToPrettyString(partner):second} ran out, intact: {intact}");

        if (TryComp<AbductorShipComponent>(ship, out var shipComp))
            _ship.Say((ship.Value, shipComp), intact ? IntactLine : LostLine);

        var ev = new AbductorMindSwapEndedEvent(ship, intact);
        RaiseLocalEvent(ref ev);
    }

    /// <summary>
    /// A mind goes home if its body is still there and it has not found itself another one in the meantime.
    /// </summary>
    private bool Returns(EntityUid mindId, EntityUid home, EntityUid away)
    {
        return TryComp<MindComponent>(mindId, out var mind)
            && !TerminatingOrDeleted(home)
            && (mind.OwnedEntity == null || mind.OwnedEntity == away || HasComp<GhostComponent>(mind.OwnedEntity));
    }

    private void StepOut(EntityUid mindId, EntityUid away)
    {
        if (CompOrNull<MindComponent>(mindId)?.OwnedEntity == away)
            _mind.TransferTo(mindId, null, createGhost: false);
    }

    private void ComeBack(EntityUid mindId, EntityUid home)
    {
        _mind.TransferTo(mindId, home);
        _stun.TryUpdateParalyzeDuration(home, ReturnStun);
        _popup.PopupEntity(Loc.GetString("abductor-swap-ended"), home, home, PopupType.LargeCaution);
    }
}

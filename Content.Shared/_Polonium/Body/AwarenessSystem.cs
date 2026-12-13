using Content.Shared._Polonium.Medical.Surgery;
using Content.Shared.Bed.Sleep;
using Content.Shared.Emoting;
using Content.Shared.Mobs.Systems;
using Content.Shared.StatusEffectNew;
using Content.Shared.StatusEffectNew.Components;
using Content.Shared.Traits.Assorted;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// What a body still notices: one place for the checks that keep a sleeping, sedated, unconscious or critical
/// body from feeling things, saying things or showing pain.
/// </summary>
public sealed partial class AwarenessSystem : EntitySystem
{
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    /// <summary>
    /// Passing out from low oxygen or organ failure.
    /// </summary>
    public static readonly EntProtoId Unconscious = "StatusEffectUnconscious";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StatusEffectContainerComponent, EmoteAttemptEvent>(OnEmoteAttempt);
    }

    /// <summary>
    /// An unconscious body does not emote. Stopped at the attempt, like sleep stops it, so the body is not told
    /// it can't; callers that ignore the action blocker (the respirator's gasp) check for themselves.
    /// </summary>
    private void OnEmoteAttempt(Entity<StatusEffectContainerComponent> ent, ref EmoteAttemptEvent args)
    {
        if (_status.HasStatusEffect(ent, Unconscious))
            args.Cancel();
    }

    /// <summary>
    /// Out cold or asleep, sedation included. Critical and dead bodies are left out: crit still gasps and whimpers.
    /// </summary>
    public bool IsUnresponsive(EntityUid body)
    {
        return _status.HasStatusEffect(body, Unconscious) || HasComp<SleepingComponent>(body);
    }

    /// <summary>
    /// Notices nothing at all: unresponsive, dead, or critical past soft crit.
    /// </summary>
    public bool IsOblivious(EntityUid body)
    {
        return IsUnresponsive(body)
            || _mobState.IsDead(body)
            || _mobState.IsCritical(body) && !_mobState.IsSoftCritical(body);
    }

    /// <summary>
    /// Kept from pain by anesthesia, painkillers or pain numbness, awake or not.
    /// </summary>
    public bool IsPainless(EntityUid body)
    {
        return _status.HasEffectComp<ForcedSleepingStatusEffectComponent>(body)
            || _status.HasEffectComp<AnalgesiaStatusEffectComponent>(body)
            || _status.HasEffectComp<PainNumbnessStatusEffectComponent>(body);
    }
}

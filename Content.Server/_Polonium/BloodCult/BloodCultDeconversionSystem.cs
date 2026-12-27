// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Chat.Systems;
using Content.Server.Jittering;
using Content.Server.Popups;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body;
using Content.Shared.Body.Systems;
using Content.Shared.Chat;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.EntityEffects;
using Content.Shared._Polonium.BloodCult;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Holy water slowly takes a cultist back from Nar'Sie. Another cultist can fight it with a ritual dagger.
/// </summary>
public sealed partial class BloodCultDeconversionSystem : EntityEffectSystem<BloodCultistComponent, BloodCultDeconvert>
{
    [Dependency] private BloodCultRuleSystem _rule = default!;
    [Dependency] private BodySystem _body = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private JitteringSystem _jittering = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StatusEffectsSystem _status = default!;

    private static readonly EntProtoId Sleeping = "StatusEffectForcedSleeping";
    private static readonly ProtoId<ReagentPrototype> HolyWater = "Holywater";
    private static readonly LocId StartScream = "blood-cult-deconversion-scream";

    /// <summary>
    /// How much holy water one touch of a ritual dagger draws out of the stomach.
    /// </summary>
    private static readonly FixedPoint2 PurgeAmount = 5;

    /// <summary>
    /// How much time one touch of a ritual dagger gives back.
    /// </summary>
    private static readonly TimeSpan PurgeTime = TimeSpan.FromSeconds(4);

    protected override void Effect(Entity<BloodCultistComponent> entity, ref EntityEffectEvent<BloodCultDeconvert> args)
    {
        if (_mobState.IsDead(entity))
            return;

        if (!EnsureComp<BloodCultDeconversionComponent>(entity, out var comp))
        {
            comp.NextTick = _timing.CurTime + comp.Interval;
            _stun.TryUpdateParalyzeDuration(entity, comp.StartParalysis);
            _chat.TrySendInGameICMessage(entity, Loc.GetString(StartScream), InGameICChatType.Speak, false, checkRadioPrefix: false, ignoreActionBlocker: true);
            _popup.PopupEntity(Loc.GetString("blood-cult-deconversion-start"), entity, entity, PopupType.LargeCaution);
        }

        comp.EndTime = _timing.CurTime + comp.Linger;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BloodCultDeconversionComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (_timing.CurTime < comp.NextTick)
                continue;

            comp.NextTick += comp.Interval;
            if (_timing.CurTime >= comp.EndTime)
            {
                _popup.PopupEntity(Loc.GetString("blood-cult-deconversion-stop"), uid, uid, PopupType.Medium);
                RemCompDeferred(uid, comp);
                continue;
            }

            if (_mobState.IsDead(uid))
                continue;

            comp.Remaining -= comp.Interval;
            if (comp.Remaining <= TimeSpan.Zero)
            {
                _rule.RemoveCultist(uid);
                continue;
            }

            Suffer((uid, comp));
        }
    }

    private void Suffer(Entity<BloodCultDeconversionComponent> ent)
    {
        _jittering.DoJitter(ent, ent.Comp.Interval * 2, true);
        if (!_mobState.IsAlive(ent))
            return;

        if (_random.Prob(ent.Comp.SpeechChance))
        {
            var words = _random.Pick(ProtoMan.Index(ent.Comp.Speech));
            _chat.TrySendInGameICMessage(ent, words, InGameICChatType.Speak, false, checkRadioPrefix: false);
        }

        if (!_random.Prob(ent.Comp.FaintChance))
            return;

        _popup.PopupEntity(_random.Pick(ProtoMan.Index(ent.Comp.FaintMessages)), ent, ent, PopupType.LargeCaution);
        _status.TryUpdateStatusEffectDuration(ent, Sleeping, ent.Comp.FaintTime);
    }

    [SubscribeLocalEvent]
    private void OnDaggerInteract(Entity<RuneDrawerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled
            || !args.CanReach
            || args.Target is not { } target
            || !_rule.TryGetRule(args.User, out _)
            || !HasComp<BloodCultistComponent>(target)
            || !TryComp<BloodCultDeconversionComponent>(target, out var comp))
        {
            return;
        }

        args.Handled = true;
        if (_body.TryGetOrgansWithComponent<StomachComponent>(target, out var stomachs))
        {
            foreach (var stomach in stomachs)
            {
                if (_solution.ResolveSolution(stomach.Owner, StomachSystem.DefaultSolutionName, ref stomach.Comp.Solution))
                    _solution.RemoveReagent(stomach.Comp.Solution.Value, HolyWater, PurgeAmount);
            }
        }

        comp.Remaining += PurgeTime;
        _popup.PopupEntity(Loc.GetString("blood-cult-deconversion-purge", ("name", Name(target))), target, PopupType.Small);
    }
}

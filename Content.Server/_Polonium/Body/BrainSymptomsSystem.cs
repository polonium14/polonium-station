using Content.Shared.CCVar;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Jittering;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.StatusEffectNew;
using Content.Shared.Stunnable;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Body;

/// <summary>
/// A damaged brain shows now and then, the more often the worse it works: headaches, dizziness, slurred
/// or stuttered speech and clumsy hands, and when it is badly damaged seizures and fainting.
/// </summary>
public sealed partial class BrainSymptomsSystem : EntitySystem
{
    [Dependency] private CirculationSystem _circulation = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedJitteringSystem _jitter = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private OrganFailureSystem _failure = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SensesSystem _senses = default!;
    [Dependency] private StatusEffectsSystem _status = default!;
    [Dependency] private SharedStunSystem _stun = default!;

    private static readonly EntProtoId Woozy = "StatusEffectWoozy";
    private static readonly EntProtoId Slurred = "StatusEffectSlurred";
    private static readonly EntProtoId Stutter = "StatusEffectStutter";
    private static readonly EntProtoId Clumsy = "StatusEffectClumsyDrunk";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DizzyTime = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan SpeechTime = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ClumsyTime = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SeizureTime = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan FaintTime = TimeSpan.FromSeconds(5);

    private enum Symptom
    {
        Headache,
        Dizzy,
        Speech,
        Clumsy,
        Seizure,
        Faint,
    }

    private const int MildSymptoms = (int) Symptom.Seizure;
    private const int AllSymptoms = (int) Symptom.Faint + 1;

    private TimeSpan _next;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _next)
            return;

        _next = _timing.CurTime + Interval;

        var below = _cfg.GetCVar(CCVars.OrgansBrainSymptomsBelow);
        var seizureBelow = _cfg.GetCVar(CCVars.OrgansBrainSeizureBelow);
        var chance = _cfg.GetCVar(CCVars.OrgansBrainSymptomChance);
        if (below <= 0f)
            return;

        var query = EntityQueryEnumerator<HumanoidProfileComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            // Asleep, sedated or out cold, a damaged brain shows nothing.
            if (_senses.GetBrainEfficiency(uid) is not { } brain
                || brain >= below
                || _mobState.IsIncapacitated(uid)
                || _circulation.IsUnresponsive(uid)
                || !_random.Prob(Math.Clamp(chance * (1f - brain / below), 0f, 1f)))
                continue;

            var symptom = (Symptom) _random.Next(brain < seizureBelow ? AllSymptoms : MildSymptoms);
            Show(uid, symptom);
        }
    }

    private void Show(EntityUid body, Symptom symptom)
    {
        switch (symptom)
        {
            case Symptom.Headache:
                // Painkillers and anesthesia hide the headache.
                if (!_failure.FeelsNoPain(body))
                    _popup.PopupEntity(Loc.GetString("brain-symptom-headache"), body, body, PopupType.SmallCaution);
                break;
            case Symptom.Dizzy:
                _popup.PopupEntity(Loc.GetString("brain-symptom-dizzy"), body, body, PopupType.SmallCaution);
                _status.TryUpdateStatusEffectDuration(body, Woozy, DizzyTime);
                break;
            case Symptom.Speech:
                _status.TryUpdateStatusEffectDuration(body, _random.Prob(0.5f) ? Slurred : Stutter, SpeechTime);
                break;
            case Symptom.Clumsy:
                _popup.PopupEntity(Loc.GetString("brain-symptom-clumsy"), body, body, PopupType.SmallCaution);
                _status.TryUpdateStatusEffectDuration(body, Clumsy, ClumsyTime);
                break;
            case Symptom.Seizure:
                _popup.PopupEntity(Loc.GetString("brain-symptom-seizure", ("name", Identity.Entity(body, EntityManager))),
                    body,
                    Filter.PvsExcept(body),
                    true,
                    PopupType.MediumCaution);
                _popup.PopupEntity(Loc.GetString("brain-symptom-seizure-self"), body, body, PopupType.MediumCaution);
                _stun.TryKnockdown(body, SeizureTime);
                _jitter.DoJitter(body, SeizureTime * 1.5, true);
                break;
            case Symptom.Faint:
                _popup.PopupEntity(Loc.GetString("brain-symptom-faint"), body, body, PopupType.MediumCaution);
                _status.TryUpdateStatusEffectDuration(body, CirculationSystem.Unconscious, FaintTime);
                break;
        }
    }
}

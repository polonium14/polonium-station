using Content.Server.Body.Components;
using Content.Server.Chat.Systems;
using Content.Shared._Polonium.Body;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Polonium.Body;

/// <summary>
/// A body whose oxygen saturation reads low coughs now and then, and gasps when it reads very low,
/// so a missing lung or heavy smoking shows before the patient starts to suffocate. A player's sound fades too.
/// </summary>
public sealed partial class LowOxygenSymptomsSystem : EntitySystem
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private CirculationSystem _circulation = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private IRobustRandom _random = default!;

    private static readonly ProtoId<EmotePrototype> Cough = "Cough";
    private static readonly ProtoId<EmotePrototype> Gasp = "Gasp";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MuffleInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Smaller changes of the muffling are not sent, the client eases between values anyway.
    /// </summary>
    private const float MuffleStep = 0.02f;

    private TimeSpan _next;
    private TimeSpan _nextMuffle;

    /// <summary>
    /// Whether the body's saturation reads low enough to show: below the cough threshold, awake and alive.
    /// A sleeping or sedated body shows nothing; the analyzer still reads its SpO2.
    /// </summary>
    public bool HasSymptoms(EntityUid body, out bool severe)
    {
        severe = false;
        if (_mobState.IsIncapacitated(body)
            || _circulation.IsUnresponsive(body)
            || _circulation.ReadSpO2(body) is not { } spo2
            || spo2 >= _cfg.GetCVar(CCVars.OrgansCoughSpO2))
            return false;

        severe = spo2 < _cfg.GetCVar(CCVars.OrgansGaspSpO2);
        return true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime >= _nextMuffle)
        {
            _nextMuffle = _timing.CurTime + MuffleInterval;
            UpdateMuffle();
        }

        if (_timing.CurTime < _next)
            return;

        _next = _timing.CurTime + Interval;

        var chance = _cfg.GetCVar(CCVars.OrgansCoughChance);
        var query = EntityQueryEnumerator<RespiratorComponent, HumanoidProfileComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            if (!HasSymptoms(uid, out var severe) || !_random.Prob(chance))
                continue;

            _chat.TryEmoteWithChat(uid, severe ? Gasp : Cough, ChatTransmitRange.HideChat, ignoreActionBlocker: true);
        }
    }

    /// <summary>
    /// Sets how much a player's sound is muffled: nothing above the start, growing to the most at the full reading.
    /// The dead and those in critical condition are left to the death blackout, which owns the volume then.
    /// </summary>
    private void UpdateMuffle()
    {
        var start = _cfg.GetCVar(CCVars.OrgansMuffleSpO2);
        var full = _cfg.GetCVar(CCVars.OrgansMuffleFullSpO2);
        var max = _cfg.GetCVar(CCVars.OrgansMuffleMax);

        var query = EntityQueryEnumerator<ActorComponent, RespiratorComponent>();
        while (query.MoveNext(out var uid, out _, out _))
        {
            var level = 0f;
            if (!_mobState.IsIncapacitated(uid) && _circulation.ReadSpO2(uid) is { } spo2 && spo2 < start && start > full)
                level = Math.Clamp((start - spo2) / (start - full), 0f, 1f) * max;

            if (level <= 0f)
            {
                RemCompDeferred<HypoxiaMuffleComponent>(uid);
                continue;
            }

            var muffle = EnsureComp<HypoxiaMuffleComponent>(uid);
            if (MathF.Abs(muffle.Level - level) < MuffleStep)
                continue;

            muffle.Level = level;
            Dirty(uid, muffle);
        }
    }
}

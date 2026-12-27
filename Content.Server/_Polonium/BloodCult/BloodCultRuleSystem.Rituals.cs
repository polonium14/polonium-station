// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Database;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Rituals, the power they give and what the power does.
/// </summary>
public sealed partial class BloodCultRuleSystem
{
    private static readonly SoundSpecifier PowerSound = new SoundPathSpecifier("/Audio/Ambience/Antag/creepyshriek.ogg");

    private readonly List<CultRitualPrototype> _candidates = new();

    /// <summary>
    /// Counts something a member of the cult did towards their own rituals and those of the whole cult.
    /// </summary>
    /// <param name="user">Who did it.</param>
    /// <param name="deed">What was done.</param>
    /// <param name="target">What it was done to, for rituals that need different targets.</param>
    /// <param name="amount">How many times it was done.</param>
    public void AddDeed(EntityUid user, CultDeed deed, string? target = null, int amount = 1)
    {
        if (!TryGetRule(user, out var rule))
            return;

        AddDeed(rule, deed, target, amount);

        if (!_mind.TryGetMind(user, out var mindId, out _) || !rule.Comp.Personal.TryGetValue(mindId, out var rituals))
            return;

        // Finished rituals are replaced, so the list can't be enumerated directly
        foreach (var state in rituals.ToArray())
        {
            if (!Advance(state, deed, target, amount))
                continue;

            rituals.Remove(state);
            AddRitual(rule, rituals, false, state.Ritual);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"{ToPrettyString(user):player} finished the blood cult ritual {state.Ritual}");
            AddPower(rule, ProtoMan.Index(state.Ritual).Power, Loc.GetString("blood-cult-ritual-done",
                ("name", Name(user)),
                ("ritual", Loc.GetString(ProtoMan.Index(state.Ritual).Name))));
        }
    }

    /// <summary>
    /// Counts something towards the rituals of the whole cult only.
    /// </summary>
    public void AddDeed(Entity<BloodCultRuleComponent> rule, CultDeed deed, string? target = null, int amount = 1)
    {
        foreach (var state in rule.Comp.Shared.ToArray())
        {
            if (!Advance(state, deed, target, amount))
                continue;

            rule.Comp.Shared.Remove(state);
            AddRitual(rule, rule.Comp.Shared, true, state.Ritual);
            _adminLog.Add(LogType.Action, LogImpact.Low, $"The blood cult finished the shared ritual {state.Ritual}");
            AddPower(rule, ProtoMan.Index(state.Ritual).Power, Loc.GetString("blood-cult-ritual-done-shared",
                ("ritual", Loc.GetString(ProtoMan.Index(state.Ritual).Name))));
        }
    }

    private bool Advance(CultRitualState state, CultDeed deed, string? target, int amount)
    {
        var ritual = ProtoMan.Index(state.Ritual);
        if (ritual.Deed != deed)
            return false;

        if (ritual.Unique)
        {
            if (target == null || !state.Targets.Add(target))
                return false;

            amount = 1;
        }

        state.Progress = Math.Min(state.Progress + amount, ritual.Goal);
        return state.Progress >= ritual.Goal;
    }

    private void FillPersonal(Entity<BloodCultRuleComponent> rule, EntityUid mind)
    {
        var rituals = rule.Comp.Personal.GetOrNew(mind);
        while (rituals.Count < rule.Comp.PersonalRituals && AddRitual(rule, rituals, false))
        {
        }
    }

    private void FillShared(Entity<BloodCultRuleComponent> rule)
    {
        while (rule.Comp.Shared.Count < rule.Comp.SharedRituals && AddRitual(rule, rule.Comp.Shared, true))
        {
        }
    }

    /// <summary>
    /// Draws a ritual of a different kind than the current ones and the one that was just finished.
    /// </summary>
    private bool AddRitual(Entity<BloodCultRuleComponent> rule, List<CultRitualState> rituals, bool shared, ProtoId<CultRitualPrototype>? finished = null)
    {
        _candidates.Clear();
        foreach (var ritual in ProtoMan.EnumeratePrototypes<CultRitualPrototype>())
        {
            if (ritual.Shared != shared
                || ritual.ID == finished?.Id
                || rituals.Exists(state => state.Ritual == ritual.ID)
                || ritual.Deed == CultDeed.CultFull && IsFull(rule))
            {
                continue;
            }

            _candidates.Add(ritual);
        }

        if (_candidates.Count == 0)
            return false;

        rituals.Add(new CultRitualState(RobustRandom.Pick(_candidates).ID));
        return true;
    }

    /// <summary>
    /// Gives power to the cult and tells it why.
    /// </summary>
    public void AddPower(Entity<BloodCultRuleComponent> rule, int amount, string reason)
    {
        var comp = rule.Comp;
        var wasFull = comp.Power >= comp.FullPower;
        comp.Power = Math.Clamp(comp.Power + amount, 0, comp.FullPower);
        Announce(rule, Loc.GetString("blood-cult-power-gained", ("reason", reason), ("power", comp.Power)));

        if (comp.Power >= comp.EyesPower && !comp.Eyes && comp.EyesTime == null)
        {
            comp.EyesTime = Timing.CurTime + comp.MarksDelay;
            Announce(rule, Loc.GetString("blood-cult-power-eyes"));
            PlayToCult(rule, PowerSound);
        }

        if (comp.Power >= comp.HaloPower && !comp.Halo && comp.HaloTime == null)
        {
            comp.HaloTime = Timing.CurTime + comp.MarksDelay;
            Announce(rule, Loc.GetString("blood-cult-power-halo"));
            PlayToCult(rule, PowerSound);
        }

        if (wasFull || comp.Power < comp.FullPower)
            return;

        Announce(rule, Loc.GetString("blood-cult-power-full"));
        PlayToCult(rule, PowerSound);
        _chatManager.SendAdminAlert(Loc.GetString("blood-cult-admin-power-full"));
        _adminLog.Add(LogType.EventRan, LogImpact.High, $"The blood cult reached full power and can summon Nar'Sie");
    }

    private void PlayToCult(EntityUid rule, SoundSpecifier sound)
    {
        var filter = Filter.Empty().AddWhereAttachedEntity(uid => _memberQuery.TryComp(uid, out var member) && member.Rule == rule);
        _audio.PlayGlobal(sound, filter, false);
    }

    private void UpdateMarks(Entity<BloodCultRuleComponent> rule)
    {
        var comp = rule.Comp;
        var changed = false;
        if (comp.EyesTime is { } eyes && Timing.CurTime >= eyes)
        {
            comp.EyesTime = null;
            comp.Eyes = true;
            changed = true;
        }

        if (comp.HaloTime is { } halo && Timing.CurTime >= halo)
        {
            comp.HaloTime = null;
            comp.Halo = true;
            changed = true;
        }

        if (!changed)
            return;

        var query = EntityQueryEnumerator<BloodCultistComponent, BloodCultMemberComponent>();
        while (query.MoveNext(out var uid, out _, out var member))
        {
            if (member.Rule == rule.Owner)
                SetMarks(uid, rule);
        }
    }

    private void SetMarks(EntityUid uid, Entity<BloodCultRuleComponent> rule)
    {
        if (!rule.Comp.Eyes && !rule.Comp.Halo)
            return;

        var marks = EnsureComp<BloodCultMarksComponent>(uid);
        marks.Eyes = rule.Comp.Eyes;
        marks.Halo = rule.Comp.Halo;
        Dirty(uid, marks);
    }

    /// <summary>
    /// Nar'Sie has come: living cultists become her harvesters and the round is about to end.
    /// </summary>
    public void OnNarsieSummoned(Entity<BloodCultRuleComponent> rule)
    {
        rule.Comp.NarsieSummoned = true;
        rule.Comp.EndTime = Timing.CurTime + rule.Comp.EndDelay;

        var cultists = new List<EntityUid>();
        var query = EntityQueryEnumerator<BloodCultistComponent, BloodCultMemberComponent>();
        while (query.MoveNext(out var uid, out _, out var member))
        {
            if (member.Rule == rule.Owner && !_mobState.IsDead(uid))
                cultists.Add(uid);
        }

        foreach (var uid in cultists)
        {
            if (!_mind.TryGetMind(uid, out var mindId, out var mind))
                continue;

            var harvester = Spawn(rule.Comp.Harvester, Transform(uid).Coordinates);
            AddMember(harvester, rule);
            _mind.TransferTo(mindId, harvester, mind: mind);
        }
    }
}

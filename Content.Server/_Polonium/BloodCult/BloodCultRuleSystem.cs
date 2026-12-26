// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Text;
using Content.Server._Polonium.BloodCult.Components;
using Content.Server.Administration.Logs;
using Content.Server.Antag;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.EUI;
using Content.Server.Mind;
using Content.Server.Popups;
using Content.Server.Revolutionary;
using Content.Server.Roles;
using Content.Server.RoundEnd;
using Content.Shared._Polonium.BloodCult;
using Content.Shared._Polonium.BloodCult.Components;
using Content.Shared._Polonium.BloodCult.Prototypes;
using Content.Shared.Antag;
using Content.Shared.Cloning.Events;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Components;
using Content.Shared.GameTicking.Rules;
using Content.Shared.Implants.Components;
using Content.Shared.Mind;
using Content.Shared.Mindshield;
using Content.Shared.Mindshield.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.NPC.Systems;
using Content.Shared.Objectives.Components;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Roles;
using Content.Shared.Roles.Components;
using Content.Shared.Stunnable;
using Robust.Server.Audio;
using Robust.Server.Player;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.BloodCult;

/// <summary>
/// Who belongs to the blood cult, how many of them there can be, and how it all ends.
/// </summary>
public sealed partial class BloodCultRuleSystem : GameRuleSystem<BloodCultRuleComponent>
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private AudioSystem _audio = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private MindShieldSystem _mindShield = default!;
    [Dependency] private MindSystem _mind = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private RoleSystem _role = default!;
    [Dependency] private RoundEndSystem _roundEnd = default!;
    [Dependency] private SharedBloodCultSystem _cult = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private EntityQuery<BloodCultMemberComponent> _memberQuery = default!;
    [Dependency] private EntityQuery<BloodCultRuleComponent> _ruleQuery = default!;

    private const string ClonedComponent = "BloodCultist";
    private static readonly TimeSpan DeconversionStun = TimeSpan.FromSeconds(2);

    protected override void Started(Entity<BloodCultRuleComponent, GameRuleComponent> entity, ref GameRuleStartedEvent args)
    {
        base.Started(entity, ref args);

        FillShared((entity.Owner, entity.Comp1));
    }

    protected override void ActiveTick(EntityUid uid, BloodCultRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        UpdateMarks((uid, component));

        if (component.EndTime is not { } end || Timing.CurTime < end)
            return;

        component.EndTime = null;
        _roundEnd.EndRound();
    }

    protected override void AppendRoundEndText(Entity<BloodCultRuleComponent> rule, ref RoundEndTextAppendEvent args)
    {
        base.AppendRoundEndText(rule, ref args);

        args.AddLine(Loc.GetString(rule.Comp.NarsieSummoned ? "blood-cult-round-end-win" : "blood-cult-round-end-loss"));
        args.AddLine(Loc.GetString("blood-cult-round-end-power", ("power", rule.Comp.Power), ("sacrificed", rule.Comp.Sacrificed)));
        if (GetPrisonerNames(rule) is { } prisoners)
            args.AddLine(Loc.GetString("blood-cult-round-end-prisoners", ("names", prisoners)));

        foreach (var (_, data, name) in _antag.GetAntagIdentifiers(rule.Owner))
        {
            args.AddLine(Loc.GetString("blood-cult-round-end-name", ("name", name), ("username", data.UserName)));
        }

        args.AddLine(string.Empty);
    }

    #region Members

    /// <summary>
    /// Finds the cult an entity belongs to.
    /// </summary>
    public bool TryGetRule(EntityUid uid, out Entity<BloodCultRuleComponent> rule)
    {
        rule = default;
        if (!_memberQuery.TryComp(uid, out var member) || !_ruleQuery.TryComp(member.Rule, out var comp))
            return false;

        rule = (member.Rule, comp);
        return true;
    }

    /// <summary>
    /// Makes an entity serve the cult, without giving it any powers.
    /// </summary>
    public void AddMember(EntityUid uid, Entity<BloodCultRuleComponent> rule)
    {
        // The rule has to be set before the component starts up
        if (_memberQuery.TryComp(uid, out var member))
            member.Rule = rule;
        else
            AddComp(uid, new BloodCultMemberComponent { Rule = rule });

        _faction.AddFaction(uid, rule.Comp.Faction);

        EnsureComp<ActiveRadioComponent>(uid).Channels.Add(rule.Comp.Channel);
        EnsureComp<IntrinsicRadioReceiverComponent>(uid);
        if (!EnsureComp<IntrinsicRadioTransmitterComponent>(uid, out var transmitter))
            transmitter.Channels.Clear();

        transmitter.Channels.Add(rule.Comp.Channel);
    }

    /// <summary>
    /// Takes an entity out of the cult.
    /// </summary>
    public void RemoveMember(EntityUid uid)
    {
        if (!TryGetRule(uid, out var rule))
            return;

        _faction.RemoveFaction(uid, rule.Comp.Faction);
        var channel = rule.Comp.Channel;
        if (TryComp<ActiveRadioComponent>(uid, out var active) && active.Channels.Remove(channel) && active.Channels.Count == 0)
        {
            RemComp(uid, active);
            RemComp<IntrinsicRadioReceiverComponent>(uid);
        }

        if (TryComp<IntrinsicRadioTransmitterComponent>(uid, out var transmitter) && transmitter.Channels.Remove(channel) && transmitter.Channels.Count == 0)
            RemComp(uid, transmitter);

        RemComp<BloodCultMemberComponent>(uid);
    }

    /// <summary>
    /// Turns somebody into a full cultist.
    /// </summary>
    public void AddCultist(EntityUid uid, Entity<BloodCultRuleComponent> rule)
    {
        AddMember(uid, rule);
        EnsureComp<BloodCultistComponent>(uid);
        EnsureComp<BloodCultSpellsComponent>(uid);
        SetMarks(uid, rule);

        RemComp<BloodCultPrisonerComponent>(uid);
        rule.Comp.Prisoners.Remove(uid);

        if (_mind.TryGetMind(uid, out var mindId, out var mind))
        {
            if (!_role.MindHasRole<BloodCultistRoleComponent>(mindId))
                _role.MindAddRole(mindId, rule.Comp.CultistRole, mind, true);

            foreach (var objective in rule.Comp.Objectives)
            {
                if (!_mind.TryFindObjective((mindId, mind), objective, out _))
                    _mind.TryAddObjective(mindId, mind, objective);
            }

            FillPersonal(rule, mindId);
        }

        RefreshLimit(rule);
        if (IsFull(rule))
            AddDeed(rule, CultDeed.CultFull);
    }

    /// <summary>
    /// Frees a cultist, who forgets everything about the cult.
    /// </summary>
    public void RemoveCultist(EntityUid uid)
    {
        if (!_cult.IsCultist(uid) || !TryGetRule(uid, out var rule))
            return;

        RemComp<BloodCultistComponent>(uid);
        RemComp<BloodCultSpellsComponent>(uid);
        RemComp<BloodCultMarksComponent>(uid);
        RemComp<BloodCultEmpoweredComponent>(uid);
        RemComp<BloodCultDeconversionComponent>(uid);
        RemoveMember(uid);

        _stun.TryUpdateParalyzeDuration(uid, DeconversionStun);
        _popup.PopupEntity(Loc.GetString("blood-cult-deconverted-others", ("name", Name(uid))), uid, PopupType.Medium);
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(uid):player} was freed from the blood cult");

        if (!_mind.TryGetMind(uid, out var mindId, out var mind))
            return;

        _role.MindRemoveRole<BloodCultistRoleComponent>(mindId);
        rule.Comp.Personal.Remove(mindId);
        for (var i = mind.Objectives.Count - 1; i >= 0; i--)
        {
            if (HasComp<BloodCultObjectiveComponent>(mind.Objectives[i]))
                _mind.TryRemoveObjective(mindId, mind, i);
        }

        if (_player.TryGetSessionById(mind.UserId, out var session))
            _eui.OpenEui(new DeconvertedEui(), session);
    }

    /// <summary>
    /// Sends a message to everyone in the cult.
    /// </summary>
    public void Announce(EntityUid rule, string message)
    {
        var wrapped = Loc.GetString("blood-cult-message", ("message", FormattedMessage.EscapeText(message)));
        var query = EntityQueryEnumerator<BloodCultMemberComponent, ActorComponent>();
        while (query.MoveNext(out var uid, out var member, out _))
        {
            if (member.Rule == rule)
                _chat.SendLine(uid, message, wrapped);
        }
    }

    /// <summary>
    /// Tells one member of the cult something in the chat.
    /// </summary>
    public void Tell(EntityUid uid, string message)
    {
        _chat.SendLine(uid, message, Loc.GetString("blood-cult-message", ("message", FormattedMessage.EscapeText(message))));
    }

    [SubscribeLocalEvent]
    private void OnAntagSelected(Entity<BloodCultRuleComponent> rule, ref AfterAntagEntitySelectedEvent args)
    {
        AddCultist(args.EntityUid, rule);
    }

    [SubscribeLocalEvent]
    private void OnCloned(Entity<BloodCultistComponent> ent, ref CloningEvent args)
    {
        if (args.Settings.Components.Contains(ClonedComponent) && TryGetRule(ent, out var rule))
            AddCultist(args.CloneUid, rule);
    }

    [SubscribeLocalEvent]
    private void OnImplanted(Entity<BloodCultistComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (HasComp<MindShieldImplantComponent>(args.Entity))
            RemoveCultist(ent);
    }

    #endregion

    #region Limit

    /// <summary>
    /// Raises the limit if there are more players than before and returns it.
    /// </summary>
    public int RefreshLimit(Entity<BloodCultRuleComponent> rule)
    {
        var comp = rule.Comp;
        var allowed = Math.Clamp(_antag.GetActivePlayerCount() / comp.PlayersPerCultist, comp.MinLimit, comp.MaxLimit);
        comp.Limit = Math.Max(comp.Limit, allowed);
        return comp.Limit;
    }

    /// <summary>
    /// Counts cultists who take up a place in the cult. Constructs, shards and the dead don't.
    /// </summary>
    public int CountLiving(EntityUid rule)
    {
        var count = 0;
        var query = EntityQueryEnumerator<BloodCultistComponent, BloodCultMemberComponent>();
        while (query.MoveNext(out var uid, out _, out var member))
        {
            if (member.Rule == rule && !_mobState.IsDead(uid))
                count++;
        }

        return count;
    }

    /// <summary>
    /// Whether the cult has no room for another cultist.
    /// </summary>
    public bool IsFull(Entity<BloodCultRuleComponent> rule)
    {
        return CountLiving(rule) >= RefreshLimit(rule);
    }

    /// <summary>
    /// Whether something protects a mind from the cult.
    /// </summary>
    public bool IsShielded(EntityUid uid)
    {
        _mindShield.GetMindshieldStatus(uid, out var shielded, out _);
        return shielded;
    }

    /// <summary>
    /// Adds a prisoner to the list everyone in the cult can see.
    /// </summary>
    public void AddPrisoner(EntityUid uid, Entity<BloodCultRuleComponent> rule)
    {
        rule.Comp.Prisoners.Add(uid);
        EnsureComp<BloodCultPrisonerComponent>(uid).Rule = rule;
        _adminLog.Add(LogType.Mind, LogImpact.Medium, $"{ToPrettyString(uid):player} became a prisoner of the full blood cult");
    }

    /// <summary>
    /// Counts a converted or imprisoned person once for each cultist who took part in it.
    /// </summary>
    public void CountSoul(EntityUid uid, List<EntityUid> invokers, Entity<BloodCultRuleComponent> rule)
    {
        if (!_mind.TryGetMind(uid, out var mindId, out _) || !rule.Comp.CountedSouls.Add(mindId))
            return;

        foreach (var invoker in invokers)
        {
            AddDeed(invoker, CultDeed.SoulTaken);
        }
    }

    [SubscribeLocalEvent]
    private void OnPrisonerShutdown(Entity<BloodCultPrisonerComponent> ent, ref ComponentShutdown args)
    {
        if (_ruleQuery.TryComp(ent.Comp.Rule, out var rule))
            rule.Prisoners.Remove(ent);
    }

    private string? GetPrisonerNames(Entity<BloodCultRuleComponent> rule)
    {
        var names = rule.Comp.Prisoners.Where(uid => Exists(uid) && !_mobState.IsDead(uid)).Select(uid => Name(uid)).ToList();
        return names.Count == 0 ? null : string.Join(", ", names);
    }

    #endregion

    #region Character window

    [SubscribeLocalEvent]
    private void OnBriefing(Entity<BloodCultistRoleComponent> ent, ref GetBriefingEvent args)
    {
        if (args.Mind.Comp.OwnedEntity is not { } body || !TryGetRule(body, out var rule))
            return;

        args.Append(GetStatus(rule, args.Mind));
    }

    [SubscribeLocalEvent]
    private void OnConstructBriefing(Entity<BloodCultConstructRoleComponent> ent, ref GetBriefingEvent args)
    {
        if (args.Mind.Comp.OwnedEntity is { } body && TryGetRule(body, out var rule))
            args.Append(GetStatus(rule, null));
    }

    /// <summary>
    /// Describes the state of the cult and its rituals to one of its members.
    /// </summary>
    public string GetStatus(Entity<BloodCultRuleComponent> rule, EntityUid? mind)
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine(Loc.GetString("blood-cult-status-power", ("power", rule.Comp.Power)));
        text.AppendLine(Loc.GetString("blood-cult-status-limit", ("count", CountLiving(rule)), ("limit", RefreshLimit(rule))));
        text.AppendLine(Loc.GetString("blood-cult-status-souls", ("count", rule.Comp.Souls)));
        if (GetPrisonerNames(rule) is { } prisoners)
            text.AppendLine(Loc.GetString("blood-cult-status-prisoners", ("names", prisoners)));

        if (mind is { } mindId && rule.Comp.Personal.TryGetValue(mindId, out var personal))
        {
            text.AppendLine();
            text.AppendLine(Loc.GetString("blood-cult-status-personal"));
            AppendRituals(text, personal);
        }

        text.AppendLine();
        text.AppendLine(Loc.GetString("blood-cult-status-shared"));
        AppendRituals(text, rule.Comp.Shared);
        return text.ToString();
    }

    private void AppendRituals(StringBuilder text, List<CultRitualState> rituals)
    {
        foreach (var state in rituals)
        {
            var ritual = ProtoMan.Index(state.Ritual);
            text.AppendLine(Loc.GetString("blood-cult-status-ritual",
                ("name", Loc.GetString(ritual.Name)),
                ("description", Loc.GetString(ritual.Description)),
                ("progress", state.Progress),
                ("goal", ritual.Goal),
                ("power", ritual.Power)));
        }
    }

    [SubscribeLocalEvent]
    private void OnObjectiveProgress(Entity<BloodCultObjectiveComponent> ent, ref ObjectiveGetProgressEvent args)
    {
        if (args.Mind.OwnedEntity is not { } body || !TryGetRule(body, out var rule))
        {
            args.Progress = 0f;
            return;
        }

        args.Progress = ent.Comp.Summoning
            ? rule.Comp.NarsieSummoned ? 1f : 0f
            : (float) rule.Comp.Power / rule.Comp.FullPower;
    }

    #endregion
}

// SPDX-FileCopyrightText: 2023 DrSmugleaf <DrSmugleaf@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 ShadowCommander <10494922+ShadowCommander@users.noreply.github.com>
// SPDX-FileCopyrightText: 2023 deltanedas <@deltanedas:kde.org>
// SPDX-FileCopyrightText: 2023 themias <89101928+themias@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Crotalus <Crotalus@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Ed <96445749+TheShuEd@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Hreno <hrenor@gmail.com>
// SPDX-FileCopyrightText: 2024 Nemanja <98561806+EmoGarbage404@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 Tayrtahn <tayrtahn@gmail.com>
// SPDX-FileCopyrightText: 2024 deltanedas <39013340+deltanedas@users.noreply.github.com>
// SPDX-FileCopyrightText: 2024 nikthechampiongr <32041239+nikthechampiongr@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 Killerqu00 <47712032+Killerqu00@users.noreply.github.com>
// SPDX-FileCopyrightText: 2025 beck-thompson <107373427+beck-thompson@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Pieter-Jan Briers <pieterjan.briers+git@gmail.com>
// SPDX-FileCopyrightText: 2026 Princess Cheeseballs <66055347+Princess-Cheeseballs@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 ScarKy0 <106310278+ScarKy0@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 Whatstone <166147148+whatston3@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 maciejwalendziuk <15122746+maciejwalendziuk@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 nikitosych <174215049+nikitosych@users.noreply.github.com>
// SPDX-FileCopyrightText: 2026 taydeo <tay@funkystation.org>
// SPDX-FileCopyrightText: 2026 taydeo <td12233a@gmail.com>
//
// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._Polonium.Objectives; // Polonium
using Content.Server.Shuttles.Systems;
using Content.Shared.Cuffs.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind;
using Content.Shared.Objectives.Components;
using Content.Shared.Objectives.Systems;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using System.Linq;
using System.Text;
using Content.Server.Objectives.Commands;
using Content.Shared._DV.CustomObjectiveSummary;
using Content.Shared._Funkystation.CCVars;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Content.Shared.Roles.Jobs;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;

namespace Content.Server.Objectives;

public sealed partial class ObjectivesSystem : SharedObjectivesSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private EmergencyShuttleSystem _emergencyShuttle = default!;
    [Dependency] private SharedJobSystem _job = default!;

    private IEnumerable<string>? _objectives;

    private bool _showGreentext;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.GameShowGreentext, value => _showGreentext = value, true);

        ProtoMan.PrototypesReloaded += CreateCompletions;
    }

    public override void Shutdown()
    {
        base.Shutdown();

        ProtoMan.PrototypesReloaded -= CreateCompletions;
    }

    /// <summary>
    /// Adds objective text for each game rule's players on round end.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnRoundEndText(ref RoundEndTextAppendEvent ev)
    {
        // go through each gamerule getting data for the roundend summary.
        var summaries = new Dictionary<string, Dictionary<string, List<(EntityUid, string)>>>();
        // POLONIUM CHANGE: list every added (not-yet-ended) game rule, not only ones still holding
        // ActiveGameRuleComponent. Antag rules that were added but lost their active component before
        // round end (e.g. dynamic/delayed rules) would otherwise vanish from the summary entirely.
        var query = EntityQueryEnumerator<GameRuleComponent>();
        var listedMinds = new HashSet<EntityUid>(); // Polonium: custom objectives of unlisted minds
        while (query.MoveNext(out var uid, out _))
        {
            var info = new ObjectivesTextGetInfoEvent(new List<(EntityUid, string)>(), string.Empty);
            RaiseLocalEvent(uid, ref info);
            if (info.Minds.Count == 0)
                continue;

            // Polonium
            foreach (var (mindId, _) in info.Minds)
            {
                listedMinds.Add(mindId);
            }
            // Polonium end

            // first group the gamerules by their agents, for example 2 different dragons
            var agent = info.AgentName;
            if (!summaries.ContainsKey(agent))
                summaries[agent] = new Dictionary<string, List<(EntityUid, string)>>();

            var prepend = new ObjectivesTextPrependEvent("");
            RaiseLocalEvent(uid, ref prepend);

            // next group them by their prepended texts
            // for example with traitor rule, group them by the codewords they share
            var summary = summaries[agent];
            if (summary.ContainsKey(prepend.Text))
            {
                // same prepended text (usually empty) so combine them
                summary[prepend.Text].AddRange(info.Minds);
            }
            else
            {
                summary[prepend.Text] = info.Minds.ToList();
            }
        }

        // Polonium: antagonists that came without a game rule
        var unlisted = new UnlistedAntagsEvent(listedMinds, summaries);
        RaiseLocalEvent(ref unlisted);
        // Polonium end

        // convert the data into summary text
        foreach (var (agent, summary) in summaries)
        {
            // first get the total number of players that were in these game rules combined
            var total = 0;
            var totalInCustody = 0;
            foreach (var (_, minds) in summary)
            {
                total += minds.Count;
                totalInCustody += minds.Count(pair => IsInCustody(pair.Item1));
            }

            var result = new StringBuilder();
            result.AppendLine(Loc.GetString("objectives-round-end-result", ("count", total), ("agent", agent)));
            if (agent == Loc.GetString("traitor-round-end-agent-name"))
            {
                result.AppendLine(Loc.GetString("objectives-round-end-result-in-custody", ("count", total), ("custody", totalInCustody), ("agent", agent)));
            }
            // next add all the players with its own prepended text
            foreach (var (prepend, minds) in summary)
            {
                if (prepend != string.Empty)
                    result.Append(prepend);

                // add space between the start text and player list
                result.AppendLine();

                AddSummary(result, agent, minds);
            }

            ev.AddLine(result.AppendLine().ToString());
        }

        AppendCustomObjectiveMinds(ref ev, listedMinds); // Polonium: admin objectives of non-antags
    }

    /// <summary>
    /// Generates a summary for a list of antag minds based on their agent.
    /// Contains the objective issuer, objectives and completion rate.
    /// </summary>
    private void AddSummary(StringBuilder result, string agent, List<(EntityUid, string)> minds,
        string withObjectivesLoc = "objectives-with-objectives") // Polonium: header for minds without an antag role
    {
        var agentSummaries = new List<(string summary, float successRate, int completedObjectives)>();

        foreach (var (mindId, name) in minds)
        {
            if (!TryComp<MindComponent>(mindId, out var mind))
                continue;

            var title = GetTitle((mindId, mind), name);
            var custody = IsInCustody(mindId, mind) ? Loc.GetString("objectives-in-custody") : string.Empty;

            var objectives = mind.Objectives;
            if (objectives.Count == 0)
            {
                agentSummaries.Add((Loc.GetString("objectives-no-objectives", ("custody", custody), ("title", title), ("agent", agent)), 0f, 0));
                continue;
            }

            var completedObjectives = 0;
            var totalObjectives = 0;
            var agentSummary = new StringBuilder();
            agentSummary.AppendLine(Loc.GetString(withObjectivesLoc, ("custody", custody), ("title", title), ("agent", agent))); // Polonium: withObjectivesLoc

            foreach (var objectiveGroup in objectives.GroupBy(o => Comp<ObjectiveComponent>(o).Issuer))
            {
                //TO DO:
                //check for the right group here. Getting the target issuer is easy: objectiveGroup.Key
                //It should be compared to the type of the group's issuer.
                if (!ProtoMan.TryIndex(objectiveGroup.Key, out var issuer))
                {
                    Log.Error($"Found incorrect objective issuer {issuer} when generating round end text.");
                    continue;
                }

                agentSummary.AppendLine(issuer.LocalizedName);

                foreach (var objective in objectiveGroup)
                {
                    var info = GetInfo(objective, mindId, mind);
                    if (info == null)
                        continue;

                    var objectiveTitle = info.Value.Title;
                    var progress = info.Value.Progress;
                    totalObjectives++;

                    agentSummary.Append("- ");
                    if (!_showGreentext)
                    {
                        agentSummary.AppendLine(objectiveTitle);
                    }
                    else if (progress > 0.99f)
                    {
                        agentSummary.AppendLine(Loc.GetString(
                            IsCustomObjective(objective) ? "objectives-custom-objective-success" : "objectives-objective-success", // Polonium: no percentage
                            ("objective", objectiveTitle),
                            ("progress", progress)
                        ));
                        completedObjectives++;
                    }
                    else if (progress <= 0.99f && progress >= 0.5f)
                    {
                        agentSummary.AppendLine(Loc.GetString(
                            IsCustomObjective(objective) ? "objectives-custom-objective-partial-success" : "objectives-objective-partial-success", // Polonium: no percentage
                            ("objective", objectiveTitle),
                            ("progress", progress)
                        ));
                    }
                    else if (progress < 0.5f && progress > 0f)
                    {
                        agentSummary.AppendLine(Loc.GetString(
                            "objectives-objective-partial-failure",
                            ("objective", objectiveTitle),
                            ("progress", progress)
                        ));
                    }
                    else
                    {
                        agentSummary.AppendLine(Loc.GetString(
                            IsCustomObjective(objective) ? "objectives-custom-objective-fail" : "objectives-objective-fail", // Polonium: no percentage
                            ("objective", objectiveTitle),
                            ("progress", progress)
                        ));
                    }
                }
            }

            var successRate = totalObjectives > 0 ? (float)completedObjectives / totalObjectives : 0f;

            // Begin DeltaV Additions - custom objective response.
            if (_cfg.GetCVar(CCVars_Funky.PinktextEnabled)
                && TryComp<CustomObjectiveSummaryComponent>(mindId, out var customComp)
                && !string.IsNullOrWhiteSpace(customComp.ObjectiveSummary))
            {
                // We have to spit it like this to make it readable. Yeah, it sucks but for some reason the entire thing
                // is just one long string...
                var words = customComp.ObjectiveSummary.Split(" ");
                var currentLine = "";
                foreach (var word in words)
                {
                    currentLine += word + " ";

                    // magic number
                    if (currentLine.Length <= 50)
                        continue;

                    agentSummary.AppendLine(Loc.GetString("custom-objective-format", ("line", FormattedMessage.EscapeText(currentLine))));
                    currentLine = "";
                }

                agentSummary.AppendLine(Loc.GetString("custom-objective-format", ("line", FormattedMessage.EscapeText(currentLine))));
            }
            // End DeltaV Additions

            agentSummaries.Add((agentSummary.ToString(), successRate, completedObjectives));
        }

        var sortedAgents = agentSummaries.OrderByDescending(x => x.successRate)
                                       .ThenByDescending(x => x.completedObjectives);

        foreach (var (summary, _, _) in sortedAgents)
        {
            result.AppendLine(summary);
        }
    }

    public EntityUid? GetRandomObjective(EntityUid mindId, MindComponent mind, ProtoId<WeightedRandomPrototype> objectiveGroupProto, float maxDifficulty)
    {
        if (!ProtoMan.TryIndex(objectiveGroupProto, out var groupsProto))
        {
            Log.Error($"Tried to get a random objective, but can't index WeightedRandomPrototype {objectiveGroupProto}");
            return null;
        }

        // Make a copy of the weights so we don't trash the prototype by removing entries
        var groups = groupsProto.Weights.ShallowClone();

        while (_random.TryPickAndTake(groups, out var groupName))
        {
            if (!ProtoMan.TryIndex<WeightedRandomPrototype>(groupName, out var group))
            {
                Log.Error($"Couldn't index objective group prototype {groupName}");
                return null;
            }

            var objectives = group.Weights.ShallowClone();
            while (_random.TryPickAndTake(objectives, out var objectiveProto))
            {
                if (!ProtoMan.Index(objectiveProto).TryComp<ObjectiveComponent>(out var objectiveComp, EntityManager.ComponentFactory))
                    continue;

                if (objectiveComp.Difficulty <= maxDifficulty && TryCreateObjective((mindId, mind), objectiveProto, out var objective))
                    return objective;
            }
        }

        return null;
    }

    /// <summary>
    /// Returns whether a target is considered 'in custody' (cuffed on the shuttle).
    /// </summary>
    public bool IsInCustody(EntityUid mindId, MindComponent? mind = null)
    {
        if (!Resolve(mindId, ref mind))
            return false;

        // Ghosting will not save you
        bool originalEntityInCustody = false;
        EntityUid? originalEntity = GetEntity(mind.OriginalOwnedEntity);
        if (originalEntity.HasValue && originalEntity != mind.OwnedEntity)
        {
            originalEntityInCustody = TryComp<CuffableComponent>(originalEntity, out var origCuffed) && origCuffed.CuffedHandCount > 0
                   && _emergencyShuttle.IsTargetEscaping(originalEntity.Value);
        }

        return originalEntityInCustody || (TryComp<CuffableComponent>(mind.OwnedEntity, out var cuffed) && cuffed.CuffedHandCount > 0
               && _emergencyShuttle.IsTargetEscaping(mind.OwnedEntity.Value));
    }

    /// <summary>
    /// Get the title for a player's mind used in round end.
    /// Pass in the original entity name which is shown alongside username.
    /// </summary>
    public string GetTitle(Entity<MindComponent?> mind, string name)
    {
        if (Resolve(mind, ref mind.Comp) &&
            mind.Comp.OriginalOwnerUserId != null &&
            _player.TryGetPlayerData(mind.Comp.OriginalOwnerUserId.Value, out var sessionData))
        {
            var username = sessionData.UserName;

            var nameWithJobMaybe = name;
            if (_job.MindTryGetJobName(mind, out var jobName))
                nameWithJobMaybe += ", " + jobName;

            return Loc.GetString("objectives-player-user-named", ("user", username), ("name", nameWithJobMaybe));
        }

        return Loc.GetString("objectives-player-named", ("name", name));
    }


    private void CreateCompletions(PrototypesReloadedEventArgs unused)
    {
        CreateCompletions();
    }

    /// <summary>
    /// Get all objective prototypes by their IDs.
    /// This is used for completions in <see cref="AddObjectiveCommand"/>
    /// </summary>
    public IEnumerable<string> Objectives()
    {
        if (_objectives == null)
            CreateCompletions();

        return _objectives!;
    }

    private void CreateCompletions()
    {
        _objectives = ProtoMan.EnumeratePrototypes<EntityPrototype>()
            .Where(p => p.HasComp<ObjectiveComponent>(EntityManager.ComponentFactory))
            .Select(p => p.ID)
            .Order();
    }
}

/// <summary>
/// Raised on the game rule to get info for any objectives.
/// If its minds list is set then the players will have their objectives shown in the round end text.
/// AgentName is the generic name for a player in the list.
/// </summary>
/// <remarks>
/// The objectives system already checks if the game rule is added so you don't need to check that in this event's handler.
/// </remarks>
[ByRefEvent]
public record struct ObjectivesTextGetInfoEvent(List<(EntityUid, string)> Minds, string AgentName);

/// <summary>
/// Raised on the game rule before text for each agent's objectives is added, letting you prepend something.
/// </summary>
[ByRefEvent]
public record struct ObjectivesTextPrependEvent(string Text);

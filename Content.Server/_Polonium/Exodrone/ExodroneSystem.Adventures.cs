using System.Linq;
using Content.Shared._Polonium.Exodrone;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    private void StartAdventure(Entity<ExodroneComponent> ent, ExodroneAdventurePrototype prototype)
    {
        var run = new ExodroneAdventureRun(prototype);
        foreach (var tool in ent.Comp.Tools)
        {
            run.Qualities[tool] = 1;
        }

        ent.Comp.Adventure = run;
        SetStatus(ent, ExodroneStatus.Adventure);
        EnterNode(run, run.Node);
    }

    private void EnterNode(ExodroneAdventureRun run, string node)
    {
        run.Node = node;
        _revision++;
        ApplyEffects(run, run.Prototype.Nodes[node].Effects);
    }

    /// <returns>True if a trigger has moved the drone to another node.</returns>
    private bool ApplyEffects(ExodroneAdventureRun run, List<ExodroneAdventureEffect> effects)
    {
        if (effects.Count == 0)
            return false;

        foreach (var effect in effects)
        {
            var value = _random.Next(effect.Min, effect.Max + 1);
            run.Qualities[effect.Quality] = effect.Set ? value : run.Qualities.GetValueOrDefault(effect.Quality) + value;
        }

        foreach (var trigger in run.Prototype.Triggers)
        {
            // A trigger does not hold the drone in its node.
            if (trigger.Node == run.Node || !MeetsRequirements(run, trigger.Requirements))
                continue;

            EnterNode(run, trigger.Node);
            return true;
        }

        return false;
    }

    private static bool MeetsRequirements(ExodroneAdventureRun run, List<ExodroneAdventureRequirement> requirements)
    {
        return requirements.All(requirement =>
        {
            var value = run.Qualities.GetValueOrDefault(requirement.Quality);
            return (value >= requirement.Min && value <= requirement.Max) != requirement.Invert;
        });
    }

    private ExodroneScene GetAdventureScene(ExodroneComponent drone, ExodroneAdventureRun run)
    {
        var args = run.Qualities.Select(quality => (quality.Key, (object) quality.Value))
            .Append(("site", drone.Site?.Name ?? string.Empty))
            .ToArray();

        var node = run.Prototype.Nodes[run.Node];
        var options = new List<ExodroneSceneOption>();
        for (var i = 0; i < node.Choices.Count; i++)
        {
            if (MeetsRequirements(run, node.Choices[i].Requirements))
                options.Add(new ExodroneSceneOption(i, Loc.GetString(node.Choices[i].Text)));
        }

        return new ExodroneScene(node.Image, Loc.GetString(node.Text, args), options.ToArray());
    }

    private void ChooseInAdventure(Entity<ExodroneComponent> ent, ExodroneAdventureRun run, int option)
    {
        if (run.Prototype.Nodes[run.Node].Choices.ElementAtOrDefault(option) is not { } choice || !MeetsRequirements(run, choice.Requirements))
            return;

        if (ApplyEffects(run, choice.Effects))
            return;

        if (choice.Delay <= TimeSpan.Zero)
        {
            FollowChoice(ent, run, choice);
            return;
        }

        run.Pending = choice;
        StartWork(ent, ExodroneStatus.Busy, choice.Delay, Loc.GetString(choice.DelayText ?? "exodrone-status-working"));
    }

    private void FinishAdventureDelay(Entity<ExodroneComponent> ent)
    {
        var run = ent.Comp.Adventure!;
        var choice = run.Pending!;
        run.Pending = null;
        SetStatus(ent, ExodroneStatus.Adventure);
        FollowChoice(ent, run, choice);
    }

    private void FollowChoice(Entity<ExodroneComponent> ent, ExodroneAdventureRun run, ExodroneAdventureChoice choice)
    {
        if (choice.Node != null)
        {
            EnterNode(run, choice.Node);
            return;
        }

        ent.Comp.Adventure = null;
        SetStatus(ent, ExodroneStatus.Exploration);
        switch (choice.Result)
        {
            case ExodroneAdventureResult.Success:
                foreach (var loot in _tables.GetSpawns(ProtoMan.Index(_random.Pick(run.Prototype.Loot))))
                {
                    TakeLoot(ent, loot);
                }

                break;
            case ExodroneAdventureResult.Failure:
                DamageDrone(ent, GetMaxIntegrity(ent) * ent.Comp.AdventureDamage);
                break;
            case ExodroneAdventureResult.Death:
                LoseDrone(ent);
                break;
        }
    }
}

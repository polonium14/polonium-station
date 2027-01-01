using System.Linq;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Access.Components;
using Content.Shared.Random.Helpers;
using Content.Shared.Stacks;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    private const int ActOption = 0;
    private const int IgnoreOption = 1;

    private static readonly ResPath SceneRsi = new("/Textures/_Polonium/Interface/exodrone_scenes.rsi");
    private static readonly SpriteSpecifier DefaultImage = new SpriteSpecifier.Rsi(SceneRsi, "default");
    private static readonly SpriteSpecifier TradeImage = new SpriteSpecifier.Rsi(SceneRsi, "trade");

    /// <param name="index">Index of a known encounter to go back to, or null to find something new.</param>
    private void Explore(Entity<ExodroneComponent> ent, int? index)
    {
        if (ent.Comp is not { Status: ExodroneStatus.Exploration, Encounter: null, Site: { } site })
            return;

        if (index is { } known)
        {
            if (site.Events.ElementAtOrDefault(known) is ExodroneSiteEncounter { Visited: true, Remaining: > 0 } encounter)
            {
                ent.Comp.Encounter = encounter;
                _revision++;
            }

            return;
        }

        var unvisited = site.Events.Where(siteEvent => !siteEvent.Visited).ToList();
        if (unvisited.Count == 0)
        {
            AddLog(ent, Loc.GetString("exodrone-log-nothing-left", ("site", site.Name)));
            return;
        }

        var found = _random.Pick(unvisited);
        found.Visited = true;
        switch (found)
        {
            case ExodroneSiteAdventure adventure:
                AddLog(ent, Loc.GetString("exodrone-log-adventure"));
                StartAdventure(ent, adventure.Prototype);
                break;
            case ExodroneSiteEncounter encounter:
                ent.Comp.Encounter = encounter;
                if (GetDiscoveryLog(ent, encounter) is { } log)
                    AddLog(ent, log);
                _revision++;
                break;
            default:
                AddLog(ent, _random.Pick(ProtoMan.Index(site.Prototype.Fluff)));
                break;
        }
    }

    private string? GetDiscoveryLog(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter)
    {
        return encounter.Prototype.Encounter switch
        {
            ExodroneResourceEncounter resource => Loc.GetString(resource.DiscoveryLog),
            ExodroneIdStyleEncounter style => Loc.GetString(style.DiscoveryLog),
            ExodroneTraderEncounter trader => GetTraderText(ent, encounter, trader, "exodrone-log-trader", "exodrone-log-trader-unknown"),
            _ => null,
        };
    }

    private string GetTraderText(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter, ExodroneTraderEncounter trader, LocId text, LocId unknown)
    {
        var name = Loc.GetString(encounter.Prototype.Name);
        if (!HasTool(ent, trader.Tool) || encounter.Wants == null)
            return Loc.GetString(unknown, ("name", name));

        return Loc.GetString(text,
            ("name", name),
            ("wants", Loc.GetString(encounter.Wants.Name)),
            ("gives", ProtoMan.Index(encounter.Gives).Name),
            ("amount", encounter.Remaining));
    }

    private static bool HasTool(ExodroneComponent drone, ProtoId<ExodroneToolPrototype>? tool)
    {
        return tool == null || drone.Tools.Contains(tool.Value);
    }

    private static bool HasTool(Entity<ExodroneComponent> ent, ProtoId<ExodroneToolPrototype>? tool)
    {
        return HasTool(ent.Comp, tool);
    }

    /// <summary>
    /// Whether the drone can do what the encounter offers. Dangers can always be faced.
    /// </summary>
    private bool CanAct(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter)
    {
        // Another drone could have taken the last one.
        if (encounter.Prototype.Encounter is not ExodroneDangerEncounter && encounter.Remaining <= 0)
            return false;

        return encounter.Prototype.Encounter switch
        {
            ExodroneResourceEncounter resource => HasTool(ent, resource.Tool),
            ExodroneTraderEncounter trader => HasTool(ent, trader.Tool) && FindTradeGood(ent, encounter) is { } good && HasRoomForTrade(ent, good),
            ExodroneIdStyleEncounter => FindIdCard(ent) != null,
            _ => true,
        };
    }

    /// <summary>
    /// Giving away a part of a stack does not free a slot for what the trader gives.
    /// </summary>
    private bool HasRoomForTrade(Entity<ExodroneComponent> ent, EntityUid good)
    {
        return GetFreeSlots(ent) > 0 || !TryComp<StackComponent>(good, out var stack) || stack.Count <= 1;
    }

    private EntityUid? FindTradeGood(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter)
    {
        return GetCargo(ent).ContainedEntities.Cast<EntityUid?>().FirstOrDefault(item => IsTradeGood(item!.Value, encounter.Wants!));
    }

    private bool IsTradeGood(EntityUid item, ExodroneTradeGood good)
    {
        if (good.Whitelist != null)
            return _whitelist.IsValid(good.Whitelist, item);

        return Prototype(item) is { } prototype
               && ProtoMan.EnumerateAllParents<EntityPrototype>(prototype.ID, true).Any(parent => parent.id == good.Prototype);
    }

    private EntityUid? FindIdCard(Entity<ExodroneComponent> ent)
    {
        return GetCargo(ent).ContainedEntities.Cast<EntityUid?>().FirstOrDefault(item => HasComp<IdCardComponent>(item));
    }

    private ExodroneScene GetEncounterScene(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter)
    {
        var ignore = new ExodroneSceneOption(IgnoreOption, Loc.GetString("exodrone-action-ignore"));
        ExodroneSceneOption Act(string text) => new(ActOption, text, CanAct(ent, encounter));

        switch (encounter.Prototype.Encounter)
        {
            case ExodroneDangerEncounter danger:
            {
                var safe = HasTool(ent, danger.Tool);
                (string, object) name = ("name", encounter.DangerName);
                var text = Loc.GetString(danger.Description, name) + "\n" + Loc.GetString(safe ? danger.ToolDescription : danger.NoToolDescription, name);
                return new ExodroneScene(DefaultImage, text, [Act(Loc.GetString(safe ? danger.ToolAction : danger.NoToolAction))]);
            }
            case ExodroneResourceEncounter resource:
            {
                var text = Loc.GetString(resource.Description) + "\n" + Loc.GetString(HasTool(ent, resource.Tool) ? resource.ToolDescription : resource.NoToolDescription);
                return new ExodroneScene(DefaultImage, text, [Act(Loc.GetString(resource.Action)), ignore]);
            }
            case ExodroneTraderEncounter trader:
            {
                var text = GetTraderText(ent, encounter, trader, "exodrone-trader-description", "exodrone-trader-description-unknown");
                return new ExodroneScene(TradeImage, text, [Act(Loc.GetString("exodrone-action-trade")), ignore]);
            }
            case ExodroneIdStyleEncounter style:
                return new ExodroneScene(TradeImage, Loc.GetString(style.Description), [Act(Loc.GetString(style.Action)), ignore]);
            default:
                throw new NotImplementedException($"No scene for {encounter.Prototype.Encounter.GetType()}");
        }
    }

    private void ChooseInEncounter(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter, int option)
    {
        if (option == IgnoreOption && encounter.Prototype.Encounter is not ExodroneDangerEncounter)
        {
            EndEncounter(ent);
            return;
        }

        if (option != ActOption || !CanAct(ent, encounter))
            return;

        if (encounter.Prototype.Encounter is ExodroneResourceEncounter resource)
        {
            encounter.Remaining--;
            StartWork(ent, ExodroneStatus.Busy, resource.Delay, Loc.GetString(resource.DelayText));
            return;
        }

        EndEncounter(ent);
        switch (encounter.Prototype.Encounter)
        {
            case ExodroneDangerEncounter danger when HasTool(ent, danger.Tool):
                AddLog(ent, Loc.GetString(danger.AvoidedLog, ("name", encounter.DangerName)));
                break;
            case ExodroneDangerEncounter danger:
                DamageDrone(ent, danger.Damage);
                break;
            case ExodroneTraderEncounter:
                encounter.Remaining--;
                Trade(ent, encounter);
                break;
            case ExodroneIdStyleEncounter style:
                encounter.Remaining--;
                var card = FindIdCard(ent)!.Value;
                var look = EnsureComp<ExodroneIdCardStyleComponent>(card);
                look.State = _random.Pick(style.Styles);
                Dirty(card, look);
                AddLog(ent, Loc.GetString(style.SuccessLog, ("card", Name(card))));
                break;
        }
    }

    private void EndEncounter(Entity<ExodroneComponent> ent)
    {
        ent.Comp.Encounter = null;
        _revision++;
    }

    private void FinishResource(Entity<ExodroneComponent> ent)
    {
        var resource = (ExodroneResourceEncounter) ent.Comp.Encounter!.Prototype.Encounter;
        EndEncounter(ent);
        AddLog(ent, Loc.GetString(resource.SuccessLog));
        foreach (var loot in _tables.GetSpawns(resource.Loot))
        {
            TakeLoot(ent, loot);
        }

        SetStatus(ent, ExodroneStatus.Exploration);
    }

    private void Trade(Entity<ExodroneComponent> ent, ExodroneSiteEncounter encounter)
    {
        var good = FindTradeGood(ent, encounter)!.Value;
        AddLog(ent, Loc.GetString("exodrone-log-traded", ("item", Name(good))));
        if (TryComp<StackComponent>(good, out var stack) && stack.Count > 1)
            _stack.ReduceCount((good, stack), 1);
        else
            Del(good);

        TakeLoot(ent, encounter.Gives);
    }
}

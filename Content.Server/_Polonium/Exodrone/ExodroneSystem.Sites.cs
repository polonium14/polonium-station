using System.Linq;
using Content.Shared._Polonium.Exodrone;
using Content.Shared.Random.Helpers;
using Robust.Shared.Random;

namespace Content.Server._Polonium.Exodrone;

public sealed partial class ExodroneSystem
{
    private enum EventCategory : byte
    {
        Fluff,
        Danger,
        Trader,
        Resource,
    }

    private void GenerateSites(Entity<ExodroneSectorComponent> sector)
    {
        var band = sector.Comp.Band++;
        var kinds = ProtoMan.EnumeratePrototypes<ExodroneSitePrototype>().ToDictionary(kind => kind, kind => kind.Weight);
        var count = 1 + _random.Next(band - 1, band + 2);
        for (var i = 0; i < count; i++)
        {
            CreateSite(sector, _random.Pick(kinds), Math.Max(band + _random.Next(-1, 3), 1), PickAdventure);
        }
    }

    /// <summary>
    /// Makes a site that is already known and has only the given adventure. For admins.
    /// </summary>
    public string CreateAdventureSite(ExodroneAdventurePrototype adventure)
    {
        var kinds = ProtoMan.EnumeratePrototypes<ExodroneSitePrototype>().Where(kind => adventure.RequiredTraits.IsSubsetOf(kind.Traits)).ToList();
        var site = CreateSite(EnsureSector(), _random.Pick(kinds), 1, (_, _) => adventure, false);
        site.Revealed = true;
        return site.Name;
    }

    private ExodroneSite CreateSite(Entity<ExodroneSectorComponent> sector,
        ExodroneSitePrototype kind,
        int distance,
        Func<Entity<ExodroneSectorComponent>, ExodroneSitePrototype, ExodroneAdventurePrototype?> pickAdventure,
        bool encounters = true)
    {
        var name = kind.Names is { } names ? _random.Pick(ProtoMan.Index(names)) : string.Empty;
        var site = new ExodroneSite(sector.Comp.Sites.Count, kind, distance)
        {
            Name = Loc.GetString(kind.Name, ("name", name)),
            Description = Loc.GetString(kind.Description, ("name", name)),
            Coordinates = Loc.GetString("exodrone-site-coordinates", ("longitude", _random.Next(361)), ("inclination", _random.Next(91))),
        };

        if (pickAdventure(sector, kind) is { } adventure)
        {
            sector.Comp.UsedAdventures.Add(adventure.ID);
            AddEvent(site, new ExodroneSiteAdventure(adventure), adventure.Bands);
        }

        if (encounters)
        {
            AddEncounters(sector, site);
            AddConditions(sector, site);
        }

        sector.Comp.Sites.Add(site);
        _revision++;
        return site;
    }

    private ExodroneAdventurePrototype? PickAdventure(Entity<ExodroneSectorComponent> sector, ExodroneSitePrototype kind)
    {
        var possible = ProtoMan.EnumeratePrototypes<ExodroneAdventurePrototype>()
            .Where(adventure => adventure.RequiredTraits.IsSubsetOf(kind.Traits) && !sector.Comp.UsedAdventures.Contains(adventure.ID))
            .ToList();
        return possible.Count == 0 ? null : _random.Pick(possible);
    }

    private void AddEncounters(Entity<ExodroneSectorComponent> sector, ExodroneSite site)
    {
        var rewardWeight = sector.Comp.RewardWeight + sector.Comp.RewardWeightPerDistance * site.Distance;
        var categories = new Dictionary<EventCategory, float>
        {
            [EventCategory.Fluff] = sector.Comp.FluffWeight,
            [EventCategory.Danger] = sector.Comp.DangerWeight,
            [EventCategory.Trader] = rewardWeight,
            [EventCategory.Resource] = rewardWeight,
        };

        var possible = ProtoMan.EnumeratePrototypes<ExodroneEncounterPrototype>()
            .Where(encounter => CanAppear(encounter, site.Prototype))
            .ToLookup(encounter => GetCategory(encounter.Encounter));

        // From 1 or 2 events near the station up to 5-7 on the farthest sites.
        var min = (int) MathF.Ceiling(0.4f * site.Distance + 0.2f);
        var count = _random.Next(min, min + 3);
        for (var i = 0; i < count; i++)
        {
            var category = _random.Pick(categories);
            var encounters = possible[category].ToDictionary(encounter => encounter, encounter => encounter.Weight);
            // Fluff, or a category that nothing on this site belongs to.
            if (encounters.Count == 0)
                site.Events.Add(new ExodroneSiteEvent());
            else
                AddEncounter(site, _random.Pick(encounters));
        }
    }

    public static bool CanAppear(ExodroneEncounterPrototype encounter, ExodroneSitePrototype kind)
    {
        return encounter.RequiredTraits.IsSubsetOf(kind.Traits) && !encounter.ExcludedTraits.Overlaps(kind.Traits);
    }

    private static EventCategory GetCategory(ExodroneEncounter encounter)
    {
        return encounter switch
        {
            ExodroneDangerEncounter => EventCategory.Danger,
            ExodroneResourceEncounter => EventCategory.Resource,
            _ => EventCategory.Trader,
        };
    }

    private void AddEncounter(ExodroneSite site, ExodroneEncounterPrototype prototype)
    {
        var encounter = new ExodroneSiteEncounter(prototype);
        switch (prototype.Encounter)
        {
            case ExodroneDangerEncounter { Names: { } names }:
                encounter.DangerName = _random.Pick(ProtoMan.Index(names));
                break;
            case ExodroneResourceEncounter resource:
                encounter.Remaining = resource.Amount;
                break;
            case ExodroneTraderEncounter trader:
                encounter.Remaining = trader.Amount;
                encounter.Wants = _random.Pick(trader.Wants);
                encounter.Gives = _random.Pick(trader.Gives);
                break;
            case ExodroneIdStyleEncounter:
                encounter.Remaining = 1;
                break;
        }

        AddEvent(site, encounter, prototype.Bands);
    }

    private static void AddEvent(ExodroneSite site, ExodroneSiteEvent siteEvent, Dictionary<ExodroneBand, int> bands)
    {
        site.Events.Add(siteEvent);
        foreach (var (band, value) in bands)
        {
            site.Bands[band] = site.Bands.GetValueOrDefault(band) + value;
        }
    }

    private void AddConditions(Entity<ExodroneSectorComponent> sector, ExodroneSite site)
    {
        var weights = sector.Comp.ConditionWeights;
        var count = _random.Pick(Enumerable.Range(0, weights.Count).ToDictionary(i => i, i => weights[i]));
        var possible = ProtoMan.EnumeratePrototypes<ExoscanConditionPrototype>().ToList();
        for (var i = 0; i < count && possible.Count > 0; i++)
        {
            site.Conditions.Add(_random.PickAndTake(possible));
        }
    }

    private string GetSiteName(ExodroneSite site)
    {
        return site.Revealed ? site.Name : Loc.GetString("exodrone-site-unknown");
    }

    private string GetSiteDescription(ExodroneSite site)
    {
        if (!site.Revealed)
            return Loc.GetString("exodrone-site-no-data");

        var lines = new List<string> { site.Description };
        if (site.DeepScanned)
        {
            foreach (var encounter in site.Events.OfType<ExodroneSiteEncounter>())
            {
                if (encounter.Prototype.DeepScan is { } deepScan)
                    lines.Add(Loc.GetString(deepScan));
            }
        }

        return string.Join('\n', lines);
    }

    private ExodroneSiteInfo GetSiteInfo(ExodroneSite site)
    {
        return new ExodroneSiteInfo(site.Id,
            GetSiteName(site),
            GetSiteDescription(site),
            site.Coordinates,
            site.Distance,
            site.PointScanned,
            site.DeepScanned,
            site.PointScanned ? Enum.GetValues<ExodroneBand>().Select(band => site.Bands.GetValueOrDefault(band)).ToArray() : []);
    }
}

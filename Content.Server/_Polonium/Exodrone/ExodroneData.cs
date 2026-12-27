using Content.Shared._Polonium.Exodrone;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Exodrone;

/// <summary>
/// A place that drones can fly to.
/// </summary>
public sealed class ExodroneSite(int id, ExodroneSitePrototype prototype, int distance)
{
    public readonly int Id = id;
    public readonly ExodroneSitePrototype Prototype = prototype;
    public readonly int Distance = distance;
    public string Name = string.Empty;
    public string Description = string.Empty;
    public string Coordinates = string.Empty;
    public readonly Dictionary<ExodroneBand, int> Bands = new(prototype.Bands);
    public readonly List<ExodroneSiteEvent> Events = new();
    public readonly List<ExoscanConditionPrototype> Conditions = new();

    /// <summary>
    /// A point scan was done or a drone has been here.
    /// </summary>
    public bool Revealed;
    public bool PointScanned;
    public bool DeepScanned;
}

/// <summary>
/// Something to find on a site. Without anything more, it is only a message in the log.
/// </summary>
[Virtual]
public class ExodroneSiteEvent
{
    public bool Visited;
}

public sealed class ExodroneSiteAdventure(ExodroneAdventurePrototype prototype) : ExodroneSiteEvent
{
    public readonly ExodroneAdventurePrototype Prototype = prototype;
}

public sealed class ExodroneSiteEncounter(ExodroneEncounterPrototype prototype) : ExodroneSiteEvent
{
    public readonly ExodroneEncounterPrototype Prototype = prototype;

    /// <summary>
    /// How many times it can still be used.
    /// </summary>
    public int Remaining;

    /// <summary>
    /// What a danger is called on this site.
    /// </summary>
    public string DangerName = string.Empty;

    /// <summary>
    /// What a trader takes on this site.
    /// </summary>
    public ExodroneTradeGood? Wants;

    /// <summary>
    /// What a trader gives on this site.
    /// </summary>
    public EntProtoId Gives;
}

/// <summary>
/// An adventure in progress.
/// </summary>
public sealed class ExodroneAdventureRun(ExodroneAdventurePrototype prototype)
{
    public readonly ExodroneAdventurePrototype Prototype = prototype;
    public readonly Dictionary<string, int> Qualities = new(prototype.Qualities);
    public string Node = prototype.Start;

    /// <summary>
    /// The choice that is being carried out.
    /// </summary>
    public ExodroneAdventureChoice? Pending;
}

/// <summary>
/// A scan in progress. It is interrupted if its power falls.
/// </summary>
public sealed class Exoscan(ExoscanType type, ExodroneSite? site, float power, TimeSpan start, TimeSpan end, EntityUid console)
{
    public readonly ExoscanType Type = type;
    public readonly ExodroneSite? Site = site;
    public readonly float Power = power;
    public readonly TimeSpan Start = start;
    public readonly TimeSpan End = end;

    /// <summary>
    /// Told if the scan fails.
    /// </summary>
    public readonly EntityUid Console = console;
}

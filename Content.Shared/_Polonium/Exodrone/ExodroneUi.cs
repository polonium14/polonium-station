using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Exodrone;

public static class ExodroneTravel
{
    /// <summary>
    /// How far a drone has to fly between two sites, given their distances from the station. Null is the station itself.
    /// </summary>
    public static int GetDistance(int? from, int? to)
    {
        return Math.Max(Math.Abs((from ?? 0) - (to ?? 0)), 1);
    }
}

[Serializable, NetSerializable]
public enum ExodroneConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ExoscannerConsoleUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ExodroneConsoleVisuals : byte
{
    /// <summary>
    /// Whether the controlled drone waits for a decision.
    /// </summary>
    Alert,
}

[Serializable, NetSerializable]
public enum ExodroneLauncherVisuals : byte
{
    /// <summary>
    /// <see cref="ExodroneFuelType"/> of the loaded pellet.
    /// </summary>
    Fuel,
}

[Serializable, NetSerializable]
public enum ExodroneFuelType : byte
{
    None,
    Basic,
    Advanced,
    Exotic,
}

[Serializable, NetSerializable]
public enum ExoscannerVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum ExoscannerState : byte
{
    Off,
    Open,
    Ready,
    Scanning,
}

[Serializable, NetSerializable]
public enum ExoscanType : byte
{
    /// <summary>
    /// Finds new sites.
    /// </summary>
    Wide,

    /// <summary>
    /// Shows what a site is and its band readings.
    /// </summary>
    Point,

    /// <summary>
    /// Shows signs of what can be found on a site.
    /// </summary>
    Deep,
}

[Serializable, NetSerializable]
public enum ExodroneStatus : byte
{
    /// <summary>
    /// Not on an expedition. Tools can be changed.
    /// </summary>
    Idle,
    Travel,

    /// <summary>
    /// Doing something that takes time.
    /// </summary>
    Busy,

    /// <summary>
    /// On a site.
    /// </summary>
    Exploration,
    Adventure,
}

/// <summary>
/// What the consoles know about a site.
/// </summary>
[Serializable, NetSerializable]
public sealed record ExodroneSiteInfo(
    int Id,
    string Name,
    string Description,
    string Coordinates,
    int Distance,
    bool PointScanned,
    bool DeepScanned,
    int[] Bands);

/// <summary>
/// The screen of an encounter or an adventure.
/// </summary>
[Serializable, NetSerializable]
public sealed record ExodroneScene(SpriteSpecifier Image, string Text, ExodroneSceneOption[] Options);

/// <param name="Id">Sent back when the option is chosen.</param>
[Serializable, NetSerializable]
public readonly record struct ExodroneSceneOption(int Id, string Text, bool Enabled = true);

[Serializable, NetSerializable]
public readonly record struct ExodroneListEntry(NetEntity Drone, string Name, string Status, bool Controlled);

[Serializable, NetSerializable]
public readonly record struct ExodroneCargoEntry(NetEntity Item, string Name);

/// <summary>
/// An encounter on the current site that can be used again.
/// </summary>
[Serializable, NetSerializable]
public readonly record struct ExodroneKnownEncounter(int Id, string Name);

/// <summary>
/// Everything that the console shows about the drone it controls.
/// </summary>
[Serializable, NetSerializable]
public sealed class ExodroneInfo
{
    public NetEntity Drone;
    public string Name = string.Empty;
    public string StatusText = string.Empty;
    public ExodroneStatus Status;
    public float Integrity;
    public float MaxIntegrity;
    public int Slots;
    public ProtoId<ExodroneToolPrototype>[] Tools = [];
    public ExodroneCargoEntry[] Cargo = [];
    public string[] Log = [];

    /// <summary>
    /// The site the drone is on, if any.
    /// </summary>
    public int? Site;

    /// <summary>
    /// How long one unit of distance takes on the fuel that would be used.
    /// </summary>
    public TimeSpan TravelTime;

    /// <summary>
    /// Why the drone cannot travel now, or null if it can.
    /// </summary>
    public string? TravelError;

    /// <summary>
    /// What the drone is doing during <see cref="ExodroneStatus.Travel"/> and <see cref="ExodroneStatus.Busy"/>.
    /// </summary>
    public string BusyText = string.Empty;
    public TimeSpan BusyStart;
    public TimeSpan BusyEnd;

    public ExodroneKnownEncounter[] Encounters = [];
    public ExodroneScene? Scene;
}

[Serializable, NetSerializable]
public sealed class ExodroneConsoleState(bool signalLost, ExodroneListEntry[] drones, ExodroneSiteInfo[] sites, ExodroneInfo? drone)
    : BoundUserInterfaceState
{
    public readonly bool SignalLost = signalLost;
    public readonly ExodroneListEntry[] Drones = drones;
    public readonly ExodroneSiteInfo[] Sites = sites;
    public readonly ExodroneInfo? Drone = drone;
}

[Serializable, NetSerializable]
public readonly record struct ExoscanInfo(ExoscanType Type, string Text, float Power, TimeSpan Start, TimeSpan End);

/// <summary>
/// How a targeted scan of a site would go right now.
/// </summary>
/// <param name="Power">Total power of the dishes that meet the conditions.</param>
[Serializable, NetSerializable]
public sealed record ExoscanSiteInfo(ExodroneSiteInfo Site, float Power, TimeSpan PointTime, TimeSpan DeepTime, string[] Conditions);

[Serializable, NetSerializable]
public sealed class ExoscannerConsoleState(bool failed, float power, TimeSpan? wideTime, ExoscanInfo? scan, ExoscanSiteInfo[] sites)
    : BoundUserInterfaceState
{
    public readonly bool Failed = failed;
    public readonly float Power = power;

    /// <summary>
    /// How long the next wide scan would take, or null if everything in range was already found.
    /// </summary>
    public readonly TimeSpan? WideTime = wideTime;
    public readonly ExoscanInfo? Scan = scan;
    public readonly ExoscanSiteInfo[] Sites = sites;
}

[Serializable, NetSerializable]
public sealed class ExodroneSelectMessage(NetEntity drone) : BoundUserInterfaceMessage
{
    public readonly NetEntity Drone = drone;
}

[Serializable, NetSerializable]
public sealed class ExodroneReleaseMessage : BoundUserInterfaceMessage;

/// <summary>
/// The player has read that the drone was lost.
/// </summary>
[Serializable, NetSerializable]
public sealed class ExodroneConfirmLossMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ExodroneSelfDestructMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ExodroneSetToolMessage(ProtoId<ExodroneToolPrototype> tool, bool installed) : BoundUserInterfaceMessage
{
    public readonly ProtoId<ExodroneToolPrototype> Tool = tool;
    public readonly bool Installed = installed;
}

/// <param name="site">Where to go, or null to go back to the station.</param>
[Serializable, NetSerializable]
public sealed class ExodroneTravelMessage(int? site) : BoundUserInterfaceMessage
{
    public readonly int? Site = site;
}

/// <param name="encounter">An encounter to go back to, or null to look for something new.</param>
[Serializable, NetSerializable]
public sealed class ExodroneExploreMessage(int? encounter) : BoundUserInterfaceMessage
{
    public readonly int? Encounter = encounter;
}

[Serializable, NetSerializable]
public sealed class ExodroneChooseMessage(int option) : BoundUserInterfaceMessage
{
    public readonly int Option = option;
}

[Serializable, NetSerializable]
public sealed class ExodroneJettisonMessage(NetEntity item) : BoundUserInterfaceMessage
{
    public readonly NetEntity Item = item;
}

/// <param name="site">The target of a point or deep scan.</param>
[Serializable, NetSerializable]
public sealed class ExoscanStartMessage(ExoscanType type, int? site) : BoundUserInterfaceMessage
{
    public readonly ExoscanType Type = type;
    public readonly int? Site = site;
}

[Serializable, NetSerializable]
public sealed class ExoscanStopMessage : BoundUserInterfaceMessage;

/// <summary>
/// The player has read that the scan was interrupted.
/// </summary>
[Serializable, NetSerializable]
public sealed class ExoscanConfirmFailureMessage : BoundUserInterfaceMessage;

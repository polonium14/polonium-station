using Content.Shared._Polonium.Exodrone;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Dataset;
using Content.Shared.Item;
using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Exodrone;

/// <summary>
/// A drone that is launched from an <see cref="ExodroneLauncherComponent"/>, explores sites and brings back what it finds.
/// </summary>
[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneComponent : Component
{
    public const string CargoContainer = "exodrone_cargo";

    /// <summary>
    /// Slots shared by the cargo and the tools.
    /// </summary>
    [DataField]
    public int Slots = 6;

    /// <summary>
    /// The largest item that a person can put in the hold. Things found by the drone always fit.
    /// </summary>
    [DataField]
    public ProtoId<ItemSizePrototype> MaxItemSize = "Normal";

    /// <summary>
    /// What cannot leave the station, even inside of other things.
    /// </summary>
    [DataField]
    public EntityWhitelist? ForbiddenCargo;

    [DataField]
    public ProtoId<LocalizedDatasetPrototype> Names = "ExodroneNames";

    [DataField]
    public int LogSize = 15;

    [DataField]
    public ProtoId<DamageTypePrototype> DamageType = "Structural";

    /// <summary>
    /// The part of full integrity that is lost in a failed adventure.
    /// </summary>
    [DataField]
    public float AdventureDamage = 0.5f;

    [ViewVariables]
    public readonly List<ProtoId<ExodroneToolPrototype>> Tools = new();

    /// <summary>
    /// Latest first.
    /// </summary>
    [ViewVariables]
    public readonly List<string> Log = new();

    [ViewVariables]
    public ExodroneStatus Status;

    /// <summary>
    /// The site the drone is on. Null on the station.
    /// </summary>
    [ViewVariables]
    public ExodroneSite? Site;

    /// <summary>
    /// The site the drone is flying to. Null if it is going back.
    /// </summary>
    [ViewVariables]
    public ExodroneSite? Target;

    /// <summary>
    /// The encounter on the screen, if any.
    /// </summary>
    [ViewVariables]
    public ExodroneSiteEncounter? Encounter;

    [ViewVariables]
    public ExodroneAdventureRun? Adventure;

    [ViewVariables]
    public string BusyText = string.Empty;

    [ViewVariables]
    public TimeSpan BusyStart;

    /// <summary>
    /// When the travel or the current work ends. The drone is on a paused map then, so this is not moved by pausing.
    /// </summary>
    [ViewVariables]
    public TimeSpan BusyEnd;

    /// <summary>
    /// How long one unit of distance takes on the fuel used for the last launch.
    /// </summary>
    [ViewVariables]
    public TimeSpan TravelTime;

    /// <summary>
    /// The drone comes back to the launcher it started from if it still can.
    /// </summary>
    [ViewVariables]
    public EntityUid? Launcher;

    [ViewVariables]
    public EntityUid? Console;
}

[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneLauncherComponent : Component
{
    [DataField]
    public string FuelSlot = "exodrone_fuel";

    [DataField]
    public SoundSpecifier LaunchSound = new SoundPathSpecifier("/Audio/Items/Mining/fultext_launch.ogg");

    [DataField]
    public EntProtoId LaunchEffect = "ExodroneLaunchEffect";
}

[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneFuelComponent : Component
{
    [DataField(required: true)]
    public ExodroneFuelType Kind;

    /// <summary>
    /// How long one unit of distance takes on this fuel.
    /// </summary>
    [DataField(required: true)]
    public TimeSpan TravelTime;

    /// <summary>
    /// How many launches are left.
    /// </summary>
    [DataField]
    public int Uses = 5;
}

[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneConsoleComponent : Component
{
    [DataField]
    public SoundSpecifier ConnectSound = new SoundPathSpecifier("/Audio/Machines/terminal_insert_disc.ogg");

    /// <summary>
    /// Played whenever the drone starts or finishes something.
    /// </summary>
    [DataField]
    public SoundSpecifier StatusSound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg");

    [DataField]
    public SoundSpecifier LossSound = new SoundPathSpecifier("/Audio/Machines/buzz-two.ogg");

    [ViewVariables]
    public EntityUid? Drone;

    /// <summary>
    /// The controlled drone was lost and nobody has confirmed it yet.
    /// </summary>
    [ViewVariables]
    public bool SignalLost;

    /// <summary>
    /// Hash of what the last sent state was made from.
    /// </summary>
    [ViewVariables]
    public int StateHash;
}

[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExoscannerConsoleComponent : Component
{
    [DataField]
    public SoundSpecifier ScanSound = new SoundPathSpecifier("/Audio/Machines/scanning.ogg");

    [DataField]
    public SoundSpecifier FailSound = new SoundPathSpecifier("/Audio/Machines/buzz-sigh.ogg");

    /// <summary>
    /// A scan started here was interrupted and nobody has confirmed it yet.
    /// </summary>
    [ViewVariables]
    public bool Failed;

    /// <inheritdoc cref="ExodroneConsoleComponent.StateHash"/>
    [ViewVariables]
    public int StateHash;
}

/// <summary>
/// A scanner dish. All working dishes scan together.
/// </summary>
[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExoscannerComponent : Component
{
    /// <summary>
    /// How much the dish adds to the power of a scan.
    /// </summary>
    [DataField]
    public float Power = 1f;

    /// <summary>
    /// Power draw during a scan, in watts.
    /// </summary>
    [DataField]
    public float ActiveLoad = 1000f;

    /// <summary>
    /// Power draw outside of scans, in watts.
    /// </summary>
    [DataField]
    public float IdleLoad = 100f;
}

/// <summary>
/// Used on a cargo console to let the station order from a new market.
/// </summary>
[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneTradeChipComponent : Component
{
    [DataField(required: true)]
    public ProtoId<CargoMarketPrototype> Market;
}

/// <summary>
/// Space around the station as seen by scanners. There is at most one, made when it is first needed.
/// </summary>
[RegisterComponent, Access(typeof(ExodroneSystem))]
public sealed partial class ExodroneSectorComponent : Component
{
    /// <summary>
    /// The band of the last possible wide scan.
    /// </summary>
    [DataField]
    public int MaxBand = 10;

    /// <summary>
    /// Time of a wide scan of the first band with a power of 1. Grows with the square of the band.
    /// </summary>
    [DataField]
    public TimeSpan WideScanTime = TimeSpan.FromMinutes(2);

    [DataField]
    public TimeSpan MaxWideScanTime = TimeSpan.FromMinutes(10);

    [DataField]
    public TimeSpan PointScanTime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Multiplied by the distance of the site.
    /// </summary>
    [DataField]
    public TimeSpan DeepScanTime = TimeSpan.FromMinutes(3);

    [DataField]
    public float FluffWeight = 20f;

    [DataField]
    public float DangerWeight = 20f;

    /// <summary>
    /// Weight of traders and resources. <see cref="RewardWeightPerDistance"/> is added for every unit of distance.
    /// </summary>
    [DataField]
    public float RewardWeight = 10f;

    [DataField]
    public float RewardWeightPerDistance = 3f;

    /// <summary>
    /// Weight of a site having a given number of scan conditions, from none up.
    /// </summary>
    [DataField]
    public List<float> ConditionWeights = new() { 3f, 2f, 1f };

    /// <summary>
    /// How long a drone that has nowhere to land waits before it tries again.
    /// </summary>
    [DataField]
    public TimeSpan LandingRetry = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId LandingEffect = "ExodroneLaunchEffect";

    [DataField]
    public SoundSpecifier LandingSound = new SoundPathSpecifier("/Audio/Effects/metal_crunch.ogg");

    /// <summary>
    /// The band of the next wide scan.
    /// </summary>
    [ViewVariables]
    public int Band = 1;

    [ViewVariables]
    public readonly List<ExodroneSite> Sites = new();

    [ViewVariables]
    public readonly HashSet<ProtoId<ExodroneAdventurePrototype>> UsedAdventures = new();

    [ViewVariables]
    public Exoscan? Scan;

    /// <summary>
    /// Paused map that holds the drones that are away.
    /// </summary>
    [ViewVariables]
    public EntityUid? Map;
}

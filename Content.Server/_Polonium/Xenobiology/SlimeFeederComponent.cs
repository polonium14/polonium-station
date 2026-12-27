using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

public enum SlimeFeederMode : byte
{
    /// <summary>
    /// Keeps the slimes fed, but never enough for them to grow up or split.
    /// </summary>
    Maintain,

    /// <summary>
    /// Feeds the slimes until they grow up and split, unless the pen is crowded.
    /// </summary>
    Breed,
}

/// <summary>
/// A machine that feeds the slimes around it with monkey cubes.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeFeederSystem))]
public sealed partial class SlimeFeederComponent : Component
{
    public const string CubeContainer = "slime_feeder_cubes";

    [DataField]
    public SlimeFeederMode Mode = SlimeFeederMode.Maintain;

    [DataField]
    public ProtoId<TagPrototype> CubeTag = "MonkeyCube";

    [DataField]
    public int MaxCubes = 20;

    [DataField]
    public float Range = 3f;

    /// <summary>
    /// With this many slimes in range the machine stops breeding more.
    /// </summary>
    [DataField]
    public int BreedLimit = 8;

    /// <summary>
    /// How much hunger a slime gains from one cube. A live monkey is worth more, but somebody has to let it out.
    /// </summary>
    [DataField]
    public float HungerPerCube = 25f;

    /// <summary>
    /// The least hunger that a slime has to be missing for the machine to spend a cube on it while breeding.
    /// </summary>
    [DataField]
    public float MinHungerGain = 5f;

    [DataField]
    public TimeSpan FeedDelay = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How often the machine looks around while there is nothing to feed.
    /// </summary>
    [DataField]
    public TimeSpan CheckDelay = TimeSpan.FromSeconds(3);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;

    [DataField]
    public SoundSpecifier FeedSound = new SoundPathSpecifier("/Audio/Machines/ding.ogg", AudioParams.Default.WithVolume(-6f));

    [DataField]
    public SoundSpecifier ModeSound = new SoundPathSpecifier("/Audio/Machines/button.ogg");
}

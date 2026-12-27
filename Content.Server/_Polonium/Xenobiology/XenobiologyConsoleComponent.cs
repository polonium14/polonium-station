using Content.Shared.Tag;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A console for looking after slimes without going into their pen.
/// </summary>
[RegisterComponent, Access(typeof(XenobiologyConsoleSystem))]
public sealed partial class XenobiologyConsoleComponent : Component
{
    public const string SlimeContainer = "xenobiology_slimes";
    public const string CubeContainer = "xenobiology_cubes";
    public const string PotionContainer = "xenobiology_potions";

    [DataField]
    public EntProtoId EyePrototype = "XenobiologyConsoleEye";

    [DataField]
    public EntProtoId MonkeyPrototype = "MobMonkey";

    [DataField]
    public ProtoId<TagPrototype> CubeTag = "MonkeyCube";

    [DataField(required: true)]
    public List<EntProtoId> Actions = new();

    /// <summary>
    /// How far from the console its eye can go.
    /// </summary>
    [DataField]
    public float Range = 12f;

    /// <summary>
    /// How close to the eye something has to be for the console to act on it.
    /// </summary>
    [DataField]
    public float Reach = 1f;

    /// <summary>
    /// How far from the console a monkey recycler can stand.
    /// </summary>
    [DataField]
    public float RecyclerRange = 12f;

    [DataField]
    public int MaxSlimes = 5;

    [DataField]
    public int MaxCubes = 25;

    [DataField]
    public int MaxPotions = 10;

    [DataField]
    public SoundSpecifier TakeSound = new SoundPathSpecifier("/Audio/_Polonium/Effects/Xenobiology/air_suck.ogg");

    [DataField]
    public SoundSpecifier PutSound = new SoundPathSpecifier("/Audio/_Polonium/Effects/Xenobiology/air_shoot.ogg");

    [ViewVariables]
    public EntityUid? User;

    [ViewVariables]
    public readonly List<EntityUid> ActionEntities = new();
}

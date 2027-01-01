using Robust.Shared.Audio;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// A machine that presses three adult slimes into a crossbreed.
/// </summary>
[RegisterComponent, Access(typeof(SlimeCompressorSystem))]
public sealed partial class SlimeCompressorComponent : Component
{
    public const string SlimeContainer = "slimes";

    /// <summary>
    /// How many slimes go into one crossbreed.
    /// </summary>
    public const int Capacity = 3;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(40);

    /// <summary>
    /// The work left before the crossbreed is ready. It does not go down without power.
    /// </summary>
    [DataField]
    public TimeSpan Remaining;

    /// <summary>
    /// The chance of getting two crossbreeds at once.
    /// </summary>
    [DataField]
    public float BonusChance = 0.1f;

    [DataField]
    public SoundSpecifier StartSound = new SoundPathSpecifier("/Audio/Machines/reclaimer_startup.ogg");

    [DataField]
    public SoundSpecifier FinishSound = new SoundPathSpecifier("/Audio/Effects/Fluids/splat.ogg");
}

/// <summary>
/// The compressor is working right now.
/// </summary>
[RegisterComponent, Access(typeof(SlimeCompressorSystem))]
public sealed partial class ActiveSlimeCompressorComponent : Component;

using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Xenobiology;

/// <summary>
/// A machine that takes the extracts out of dead slimes. It pulls in the ones lying next to it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause, Access(typeof(SlimeGrinderSystem))]
public sealed partial class SlimeGrinderComponent : Component
{
    /// <summary>
    /// How far away the machine looks for dead slimes.
    /// </summary>
    [DataField]
    public float Range = 1.5f;

    [DataField]
    public TimeSpan ScanInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextScan;

    /// <summary>
    /// How long one slime takes.
    /// </summary>
    [DataField]
    public TimeSpan TimePerSlime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The work left before the machine lets out the extracts. It does not go down without power.
    /// </summary>
    [DataField]
    public TimeSpan Remaining;

    /// <summary>
    /// The extracts to let out once the work is done.
    /// </summary>
    [DataField]
    public Dictionary<EntProtoId, int> Yield = new();

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/Machines/reclaimer_startup.ogg");
}

/// <summary>
/// The grinder is working right now.
/// </summary>
[RegisterComponent, Access(typeof(SlimeGrinderSystem))]
public sealed partial class ActiveSlimeGrinderComponent : Component;

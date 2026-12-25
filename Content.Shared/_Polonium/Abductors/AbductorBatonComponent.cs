using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Polonium.Abductors;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, Access(typeof(AbductorBatonSystem))]
public sealed partial class AbductorBatonComponent : Component
{
    [DataField, AutoNetworkedField]
    public AbductorBatonMode Mode = AbductorBatonMode.Stun;

    /// <summary>
    /// How many hits in stun mode it takes to bring down a rested target. Each hit takes this share of its stamina.
    /// </summary>
    [DataField]
    public int StunHits = 3;

    /// <summary>
    /// How many hits in sleep mode a subdued target takes before it falls asleep.
    /// </summary>
    [DataField]
    public int SleepHits = 3;

    /// <summary>
    /// How long the target remembers the previous sleep hit. A longer pause starts the count again.
    /// </summary>
    [DataField]
    public TimeSpan SleepHitWindow = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan SleepDuration = TimeSpan.FromSeconds(60);

    [DataField]
    public TimeSpan CuffDelay = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan MarkDelay = TimeSpan.FromSeconds(4);

    [DataField]
    public EntProtoId Cuffs = "Cablecuffs";

    [DataField]
    public SoundSpecifier? ModeSound;
}

/// <summary>
/// Someone an abductor baton has started to put to sleep.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause, Access(typeof(AbductorBatonSystem))]
public sealed partial class AbductorSedationComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Hits;

    [DataField, AutoNetworkedField, AutoPausedField]
    public TimeSpan LastHit;
}

[Serializable, NetSerializable]
public enum AbductorBatonMode : byte
{
    Stun,
    Sleep,
    Cuff,
    Mark,
}

[Serializable, NetSerializable]
public enum AbductorBatonVisuals : byte
{
    Mode,
}

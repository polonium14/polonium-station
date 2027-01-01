using System.Numerics;
using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;
using Robust.Shared.Utility;

namespace Content.Shared._Polonium.Replicator.Colossus;

/// <summary>
/// Charges up, latches onto its colossus and releases the assimilation wave.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ReplicatorColossusBeaconComponent : Component
{
    [DataField]
    public TimeSpan ChargeTime = TimeSpan.FromMinutes(10);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ReadyTime;

    [DataField]
    public bool Ready;

    /// <summary>
    /// A charged beacon latches onto its colossus once it comes this close.
    /// </summary>
    [DataField]
    public float LinkRange = 6f;

    [DataField]
    public TimeSpan ReleaseDuration = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? ReleaseTime;

    [DataField]
    public bool Released;

    /// <summary>
    /// Damage taken over the release that breaks it.
    /// </summary>
    [DataField]
    public FixedPoint2 InterruptDamage = 300;

    [DataField]
    public FixedPoint2 ReleaseDamage;

    /// <summary>
    /// How much charge a broken release costs the beacon.
    /// </summary>
    [DataField]
    public TimeSpan InterruptRollback = TimeSpan.FromSeconds(150);

    /// <summary>
    /// How long the colossus stays disarmed after a broken release.
    /// </summary>
    [DataField]
    public TimeSpan InterruptDisarm = TimeSpan.FromSeconds(10);

    [DataField]
    public SpriteSpecifier? LinkBeam;

    [DataField]
    public Vector2 LinkBeamOffset;

    /// <summary>
    /// Spawned where the colossus stands, the beam ends on it.
    /// </summary>
    [DataField]
    public EntProtoId? ReleaseEffect;

    [DataField]
    public Vector2 ReleaseEffectOffset;

    [DataField]
    public SoundSpecifier? ReleaseSound;

    [DataField(required: true)]
    public EntProtoId Wave;

    /// <summary>
    /// The station is warned when this much time is left, longest first.
    /// </summary>
    [DataField]
    public List<TimeSpan> Warnings = new();

    [DataField]
    public int WarningsGiven;

    /// <summary>
    /// How many steps the countdown is shown in.
    /// </summary>
    [DataField]
    public int Stages = 5;

    [DataField]
    public int Stage;

    [DataField]
    public Color ReadyLightColor = Color.FromHex("#ffb030");

    [DataField]
    public TimeSpan OpenTime = TimeSpan.FromSeconds(0.8);

    [DataField]
    public SoundSpecifier? DeploySound;

    [DataField]
    public SoundSpecifier? StageSound;

    /// <summary>
    /// How much higher the stage sound plays with every stage.
    /// </summary>
    [DataField]
    public float StagePitchStep = 0.05f;

    [DataField]
    public SoundSpecifier? ReadySound;

    /// <summary>
    /// Replaces the ambient loop once the beacon is ready.
    /// </summary>
    [DataField]
    public SoundSpecifier? ReadyAmbience;

    /// <summary>
    /// Starts for everyone in the round when <see cref="MusicLead"/> is left on the countdown.
    /// </summary>
    [DataField]
    public SoundSpecifier? Music;

    [DataField]
    public TimeSpan MusicLead;

    [DataField]
    public bool MusicStarted;

    [ViewVariables]
    public ResolvedSoundSpecifier? ResolvedMusic;

    [ViewVariables]
    public EntityUid? Colossus;

    [ViewVariables]
    public EntityUid? ReleaseEffectEntity;

    [ViewVariables]
    public EntityUid? ReleaseSoundEntity;

    [ViewVariables]
    public Color? ChargingLightColor;

    [ViewVariables]
    public SoundSpecifier? ChargingAmbience;

    [ViewVariables]
    public bool? Open;
}

[Serializable, NetSerializable]
public enum ReplicatorColossusBeaconVisuals : byte
{
    Stage,
    State,
}

[Serializable, NetSerializable]
public enum ReplicatorColossusBeaconState : byte
{
    Charging,
    Ready,
    Firing,
}

public enum ReplicatorColossusBeaconVisualLayers : byte
{
    Orb,
    Claws,
    Lights,
}

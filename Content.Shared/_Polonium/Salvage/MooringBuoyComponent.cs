using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Salvage;

/// <summary>
/// Anchored on a salvage magnet object, pins it to space with the blast of a charge set off in its chamber.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class MooringBuoyComponent : Component
{
    /// <summary>
    /// Magnet object the buoy has pinned, null while it holds nothing.
    /// </summary>
    [DataField]
    public EntityUid? Grid;

    /// <summary>
    /// Item slot that holds the charge.
    /// </summary>
    [DataField]
    public string ChargeSlot = "charge";

    /// <summary>
    /// Seconds of hold for every unit of absorbed explosion intensity.
    /// </summary>
    [DataField]
    public float SecondsPerIntensity = 5f;

    /// <summary>
    /// Strongest explosion the buoy can take. A stronger one tears it apart and the rest of it goes off.
    /// </summary>
    [DataField]
    public float Capacity = 360f;

    /// <summary>
    /// When the buoy pinned the object, the start of the countdown shown to everyone aboard.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan PinnedAt;

    /// <summary>
    /// When the buoy lets go of the pinned object.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan PinnedUntil;

    /// <summary>
    /// How long before letting go the supply channel gets a radio warning.
    /// </summary>
    [DataField]
    public TimeSpan LowTimeWarning = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Whether the low time warning was already sent for the current pin.
    /// </summary>
    [DataField]
    public bool LowTimeWarned;

    /// <summary>
    /// Damage dealt to the buoy by an explosion stronger than <see cref="Capacity"/>.
    /// </summary>
    [DataField]
    public DamageSpecifier OverloadDamage = new();

    /// <summary>
    /// Smoke puffed out of the vents when a charge goes off.
    /// </summary>
    [DataField]
    public EntProtoId ExhaustEffect = "MooringBuoyExhaust";

    /// <summary>
    /// Played when the buoy takes a blast.
    /// </summary>
    [DataField]
    public SoundSpecifier BlastSound = new SoundCollectionSpecifier("ExplosionSmall");

    /// <summary>
    /// Played when the ram lands on the pile and drives it in.
    /// </summary>
    [DataField]
    public SoundSpecifier DriveSound = new SoundCollectionSpecifier("MetalSlam");

    /// <summary>
    /// Played when the buoy lets go and the ram climbs back up.
    /// </summary>
    [DataField]
    public SoundSpecifier CockSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Cock/lmg_cock.ogg");

    /// <summary>
    /// How long the ram takes to drive the pile in, shown as <see cref="MooringBuoyState.Driving"/>.
    /// </summary>
    [DataField]
    public TimeSpan DriveTime = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// How long the ram takes to climb back up, shown as <see cref="MooringBuoyState.Cocking"/>.
    /// </summary>
    [DataField]
    public TimeSpan CockTime = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// When the ram stops moving.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan RamStopsAt;

    /// <summary>
    /// How long after the buoy is activated the charge in its chamber goes off.
    /// </summary>
    [DataField]
    public TimeSpan FuseTime = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Played once when the buoy is activated and its fuse starts.
    /// </summary>
    [DataField]
    public SoundSpecifier ArmSound = new SoundPathSpecifier("/Audio/Machines/Nuke/general_beep.ogg");

    /// <summary>
    /// When the charge in the chamber goes off, null while no fuse is running.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? DetonateAt;

    /// <summary>
    /// Who started the running fuse.
    /// </summary>
    [DataField]
    public EntityUid? FuseStartedBy;
}

[Serializable, NetSerializable]
public enum MooringBuoyVisuals : byte
{
    State,
}

[Serializable, NetSerializable]
public enum MooringBuoyState : byte
{
    Idle,
    Driving,
    Pinned,
    Cocking,
}

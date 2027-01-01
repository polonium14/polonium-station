using Content.Shared.Actions;
using Content.Shared.Decals;
using Content.Shared.DoAfter;
using Content.Shared.Item;
using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// Holds one item without anyone leaving traces on it.
/// </summary>
[RegisterComponent]
public sealed partial class EvidenceBagComponent : Component
{
    public const string ContainerId = "evidence";

    /// <summary>
    /// The biggest item that fits.
    /// </summary>
    [DataField]
    public ProtoId<ItemSizePrototype> MaxSize = "Normal";

    /// <summary>
    /// Size of the empty bag. A full one is as big as what is in it.
    /// </summary>
    [DataField]
    public ProtoId<ItemSizePrototype> EmptySize = "Tiny";

    [ViewVariables]
    public ContainerSlot Contents = default!;
}

[Serializable, NetSerializable]
public enum EvidenceBagVisuals : byte
{
    Full,
}

/// <summary>
/// A crayon that quickly draws an outline around someone lying down.
/// </summary>
[RegisterComponent]
public sealed partial class ChalkComponent : Component
{
    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(2);

    [DataField]
    public ProtoId<DecalPrototype> Outline = "body";

    [DataField]
    public Color Color = Color.White;
}

[Serializable, NetSerializable]
public sealed partial class ChalkOutlineDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Puts up a limited number of holographic barriers that stay until their projector takes them down.
/// </summary>
[RegisterComponent]
public sealed partial class CrimeBarrierProjectorComponent : Component
{
    [DataField]
    public EntProtoId Barrier = "CrimeSceneBarrier";

    [DataField]
    public int MaxBarriers = 8;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(1);

    [DataField]
    public List<EntityUid> Barriers = [];
}

[Serializable, NetSerializable]
public sealed partial class CrimeBarrierDoAfterEvent : DoAfterEvent
{
    [DataField(required: true)]
    public NetCoordinates Coordinates;

    public CrimeBarrierDoAfterEvent(NetCoordinates coordinates)
    {
        Coordinates = coordinates;
    }

    public override DoAfterEvent Clone() => this;
}

/// <summary>
/// Gives its holder an action that marks the ground around them as a closed off crime scene and announces it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CrimeZoneProjectorComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionCrimeZone";

    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// Distance from the user to the frame, in tiles.
    /// </summary>
    [DataField]
    public int Radius = 4;

    /// <summary>
    /// How long the frame lasts.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(250);

    /// <summary>
    /// Counted from the moment the frame went up.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    [DataField]
    public EntProtoId Corner = "CrimeZoneCorner";

    [DataField]
    public EntProtoId Side = "CrimeZoneSide";

    [DataField]
    public ProtoId<RadioChannelPrototype> Channel = "Security";

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/_Polonium/Items/Detective/crime_zone_alarm.ogg");

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUse;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EndTime;

    [DataField]
    public List<EntityUid> Signs = [];
}

public sealed partial class ToggleCrimeZoneEvent : InstantActionEvent;

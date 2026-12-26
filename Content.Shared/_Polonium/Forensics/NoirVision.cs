using Content.Shared.Actions;
using Content.Shared.Roles;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Forensics;

/// <summary>
/// A hat that lets the detective see the world in black and white with the evidence in red, and has candy in it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class DetectiveHatComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionToggleNoirVision";

    [DataField]
    public EntityUid? ActionEntity;

    /// <summary>
    /// The only job that can use the action.
    /// </summary>
    [DataField]
    public ProtoId<JobPrototype> Job = "Detective";

    /// <summary>
    /// How far evidence is highlighted, in tiles.
    /// </summary>
    [DataField]
    public float Range = 6f;

    /// <summary>
    /// Heard when a highlighted trace is examined.
    /// </summary>
    [DataField]
    public SoundSpecifier ClueSound = new SoundPathSpecifier("/Audio/Effects/chime.ogg");

    [DataField]
    public EntProtoId Candy = "FoodCandyCorn";

    [DataField]
    public TimeSpan CandyCooldown = TimeSpan.FromMinutes(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCandy;
}

/// <summary>
/// Someone looking at the world in the noir mode. The server tells only them what to highlight.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class NoirVisionComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [AutoNetworkedField]
    public HashSet<NetEntity> Evidence = [];

    /// <summary>
    /// The hat it comes from. Server only.
    /// </summary>
    public EntityUid Hat;

    /// <summary>
    /// When the evidence around is looked up again. Server only.
    /// </summary>
    public TimeSpan NextUpdate;
}

public sealed partial class ToggleNoirVisionEvent : InstantActionEvent;

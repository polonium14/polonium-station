using Content.Shared.Objectives;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Objectives.Traitor;

/// <summary>
/// The target only has to die once, coming back to life doesn't matter.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class KillOnceConditionComponent : Component
{
    /// <summary>
    /// Set the moment the target dies.
    /// </summary>
    [ViewVariables]
    public bool Killed;
}

/// <summary>
/// Requires carrying the target's head.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class BeheadConditionComponent : Component
{
    /// <summary>
    /// The target's head, remembered when the objective is given.
    /// </summary>
    [ViewVariables]
    public EntityUid? Head;

    /// <summary>
    /// The body the head comes from.
    /// </summary>
    [ViewVariables]
    public EntityUid? Body;
}

/// <summary>
/// Requires a calling card somewhere on the target's corpse.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class CallingCardConditionComponent : Component;

/// <summary>
/// An item that counts for <see cref="CallingCardConditionComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class CallingCardComponent : Component;

/// <summary>
/// Requires carrying a photo of the target's corpse.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class CorpsePhotoConditionComponent : Component;

/// <summary>
/// A photo that shows dead bodies.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class CorpsePhotoComponent : Component
{
    /// <summary>
    /// Minds of the dead people in the frame.
    /// </summary>
    [ViewVariables]
    public HashSet<EntityUid> Minds = new();
}

/// <summary>
/// Requires carrying an item of this steal group on top of killing the target.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class KillAndTakeConditionComponent : Component
{
    [DataField(required: true)]
    public ProtoId<StealTargetGroupPrototype> StealGroup;
}

/// <summary>
/// Gives the target an objective of their own and tells them about it.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class WarnTargetComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Objective;

    [DataField(required: true)]
    public LocId Message;
}

/// <summary>
/// Done when every other objective of the owner is done.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class OtherObjectivesConditionComponent : Component;

/// <summary>
/// Requires the target to leave on an evacuation shuttle alive and out of cuffs.
/// </summary>
[RegisterComponent, Access(typeof(KillObjectivesSystem))]
public sealed partial class TargetEscapeConditionComponent : Component;

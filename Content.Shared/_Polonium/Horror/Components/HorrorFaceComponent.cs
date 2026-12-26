using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Horror.Components;

/// <summary>
/// A person with an eldritch horror on the face, or one that has just got rid of it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class HorrorFaceComponent : Component
{
    /// <summary>
    /// The horror, null once it is gone and only the blur is left.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? Horror;

    [DataField, AutoNetworkedField]
    public bool Blinded;

    [DataField, AutoNetworkedField]
    public float Blur;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan BlurEnd;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextWarning;
}

using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// Something covered in slime paint.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true), AutoGenerateComponentPause]
public sealed partial class SlimeTintComponent : Component
{
    [DataField, AutoNetworkedField]
    public Color Color = Color.White;

    /// <summary>
    /// When the paint comes off. It stays for good without it.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EndsAt;

    /// <summary>
    /// The colour of the sprite under the paint. Only the client knows it.
    /// </summary>
    [ViewVariables]
    public Color? Original;
}

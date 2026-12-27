using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Polonium.Nutrition;

/// <summary>
/// Makes an entity suffer from eating past being full: it is warned at each stage and, once its hunger satiation
/// reaches the maximum, vomits and can't eat anything nutritious for a while.
/// The slowdown and alerts of each stage are configured through the satiation prototypes.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(OvereatingSystem))]
public sealed partial class OvereatingComponent : Component
{
    /// <summary>
    /// How long nutritious food is refused after vomiting from overeating.
    /// </summary>
    [DataField]
    public TimeSpan RefusalDuration = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Nutritious food is refused until this time.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan RefusesFoodUntil;

    /// <summary>
    /// The current stage, remembered on the server so that a popup is only shown when it gets worse.
    /// </summary>
    [ViewVariables]
    public OvereatingStage Stage;
}

/// <summary>
/// How badly an entity has overeaten, from the least to the most severe.
/// </summary>
public enum OvereatingStage : byte
{
    None,
    Overeaten,
    Overstuffed,
}

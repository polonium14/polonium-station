using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation lets the user see through walls for some time.
/// </summary>
[RegisterComponent, Access(typeof(XRayMutationSystem))]
[AutoGenerateComponentPause]
public sealed partial class XRayMutationComponent : Component
{
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Chance to hurt the eyes of the user every time it is used.
    /// </summary>
    [DataField]
    public float EyeDamageChance = 0.25f;

    /// <summary>
    /// When the vision goes back to normal, null if it isn't active.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? EndTime;
}

using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Mutations;

/// <summary>
/// Randomly raises <see cref="MutationSymptomEvent"/> on the mutation while the mutated mob is alive.
/// What happens then is up to other components of the mutation.
/// </summary>
[RegisterComponent, Access(typeof(MutationSymptomSystem))]
[AutoGenerateComponentPause]
public sealed partial class MutationSymptomComponent : Component
{
    /// <summary>
    /// Chance for the symptom to show up every <see cref="Interval"/>.
    /// </summary>
    [DataField(required: true)]
    public float Chance;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Whether the symptom can only show up while the mob is conscious.
    /// </summary>
    [DataField]
    public bool RequireAwake = true;

    /// <summary>
    /// Whether the symptom can only show up while the mob is walking around.
    /// </summary>
    [DataField]
    public bool RequireMoving;

    /// <summary>
    /// Chance for the symptom to be triggered by a flash.
    /// </summary>
    [DataField]
    public float FlashChance;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRoll;
}

/// <summary>
/// Raised on a mutation with <see cref="MutationSymptomComponent"/> when its symptom should show up.
/// </summary>
[ByRefEvent]
public readonly record struct MutationSymptomEvent(EntityUid Target);

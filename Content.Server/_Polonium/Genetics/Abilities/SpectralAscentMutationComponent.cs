using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation lets the mind leave the body for some time. Using it again brings the mind back.
/// </summary>
[RegisterComponent, Access(typeof(SpectralAscentMutationSystem))]
[AutoGenerateComponentPause]
public sealed partial class SpectralAscentMutationComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Spirit;

    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);

    /// <summary>
    /// The mind goes back to the body if it gets further away than this.
    /// </summary>
    [DataField]
    public float Range = 15f;

    /// <summary>
    /// What the mind is controlling now, null if it's in the body.
    /// </summary>
    [DataField]
    public EntityUid? ActiveSpirit;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;
}

using Content.Shared._Polonium.Genetics.Mutations;
using Content.Shared.StatusEffectNew.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Hides the mutated mob while there are no lights near it.
/// </summary>
[RegisterComponent, Access(typeof(DarknessCloakMutationSystem))]
[AutoGenerateComponentPause]
public sealed partial class DarknessCloakMutationComponent : Component
{
    /// <summary>
    /// Status effect that the mob has in the dark.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId<StatusEffectComponent> Effect;

    /// <summary>
    /// How much light the mob can stand in and still be hidden.
    /// </summary>
    [DataField]
    public float MaxLight = 0.25f;

    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}

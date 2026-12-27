using Content.Shared.Dataset;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the mutated mob say a random line when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(SpeechSymptomSystem))]
public sealed partial class SpeechSymptomComponent : Component
{
    [DataField(required: true)]
    public ProtoId<LocalizedDatasetPrototype> Lines;

    /// <summary>
    /// Chance to say it on the common radio channel, if the mob has a headset.
    /// </summary>
    [DataField]
    public float RadioChance;
}

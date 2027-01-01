using Content.Shared.EntityEffects;
using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Applies effects to the mutated mob when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(EffectSymptomSystem))]
public sealed partial class EffectSymptomComponent : Component
{
    [DataField(required: true)]
    public EntityEffect[] Effects = [];

    /// <summary>
    /// Popup shown to the mutated mob.
    /// </summary>
    [DataField]
    public LocId? Popup;

    /// <summary>
    /// Popup shown to everyone else, <see cref="Popup"/> is private if this is null.
    /// </summary>
    [DataField]
    public LocId? OthersPopup;
}

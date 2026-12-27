using Content.Shared.Body;
using Content.Shared._Polonium.Genetics.Mutations;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// Regrows a missing limb of the mutated mob when the symptom shows up.
/// </summary>
[RegisterComponent, Access(typeof(LimbRegrowthMutationSystem))]
public sealed partial class LimbRegrowthMutationComponent : Component
{
    /// <summary>
    /// What can grow back, in this order.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<OrganCategoryPrototype>> Limbs = new();
}

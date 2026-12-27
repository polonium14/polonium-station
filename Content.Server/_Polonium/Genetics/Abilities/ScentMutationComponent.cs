using Content.Shared._Polonium.Genetics.Mutations;

namespace Content.Server._Polonium.Genetics.Abilities;

/// <summary>
/// The action of the mutation finds whoever touched the target item last.
/// </summary>
[RegisterComponent, Access(typeof(ScentMutationSystem))]
public sealed partial class ScentMutationComponent : Component
{
    /// <summary>
    /// How far the scent can lead.
    /// </summary>
    [DataField]
    public float Range = 60f;

    /// <summary>
    /// The trail is close below this distance.
    /// </summary>
    [DataField]
    public float CloseRange = 10f;
}

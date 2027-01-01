namespace Content.Shared._Polonium.Genetics.Abilities;

/// <summary>
/// Prevents the mutated mob from shooting guns.
/// </summary>
[RegisterComponent]
public sealed partial class NoGunsMutationComponent : Component
{
    [DataField(required: true)]
    public LocId Popup;
}

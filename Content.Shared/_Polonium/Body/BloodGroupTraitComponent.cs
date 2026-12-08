namespace Content.Shared._Polonium.Body;

/// <summary>
/// Added by a blood group trait: the body gets the group with these antigens, as far as its blood reagent knows
/// them (a Vox with "A Rh+" is Rh+), so a character keeps one group from round to round.
/// </summary>
[RegisterComponent]
public sealed partial class BloodGroupTraitComponent : Component
{
    [DataField]
    public HashSet<string> Antigens = new();
}

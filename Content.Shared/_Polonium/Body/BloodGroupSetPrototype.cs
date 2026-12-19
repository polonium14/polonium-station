using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// The blood groups of one blood reagent. The prototype ID is the ID of the blood reagent it covers,
/// so every species that bleeds that reagent shares one donor pool. A blood reagent without a set has no groups:
/// any blood of that reagent fits any body.
/// </summary>
[Prototype]
public sealed partial class BloodGroupSetPrototype : IPrototype
{
    [IdDataField, ViewVariables]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// The groups, picked for a body by weight from its DNA.
    /// </summary>
    [DataField(required: true)]
    public List<BloodGroup> Groups = new();

    /// <summary>
    /// Share of this blood that turns into the recipient's own blood in a body of another blood reagent,
    /// when the antigens that body's blood knows fit. Zero: this blood never fits another reagent.
    /// </summary>
    [DataField]
    public float ForeignEfficiency;
}

[DataDefinition]
public sealed partial class BloodGroup
{
    /// <summary>
    /// Name shown on the health analyzer, for example "A Rh+".
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// Antigens on the blood cells. Donor blood fits when every one of its antigens is also on the recipient's blood.
    /// </summary>
    [DataField]
    public HashSet<string> Antigens = new();

    /// <summary>
    /// How common the group is, relative to the other groups of the set.
    /// </summary>
    [DataField]
    public float Weight = 1f;
}

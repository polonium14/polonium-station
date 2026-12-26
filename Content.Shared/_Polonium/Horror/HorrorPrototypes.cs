using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Horror;

/// <summary>
/// A chemical the horror can pump into its host's blood from the chemicals menu.
/// </summary>
[Prototype]
public sealed partial class HorrorChemicalPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    /// <summary>
    /// Units injected per use.
    /// </summary>
    [DataField]
    public FixedPoint2 Amount = 10;

    /// <summary>
    /// Chemicals spent per use.
    /// </summary>
    [DataField]
    public int Cost = 30;

    [DataField]
    public bool Harmful;

    [DataField(required: true)]
    public LocId Description;
}

using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Kitchen;

/// <summary>
/// Microwave recipes take this entity as another prototype. For copies of food that only differ in their cargo price,
/// such as dishes from paid vending machines, so they still cook into the same recipes.
/// </summary>
[RegisterComponent]
public sealed partial class CountsAsIngredientComponent : Component
{
    /// <summary>
    /// The prototype recipes see instead of this entity's own.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Ingredient;
}

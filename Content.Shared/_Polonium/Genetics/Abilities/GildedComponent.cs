using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Genetics.Abilities;

/// <summary>
/// Makes the entity look like it is made of gold.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class GildedComponent : Component
{
    [DataField]
    public Color Color = Color.FromHex("#FFD24A");

    /// <summary>
    /// Color of the sprite before it was gilded, used only by the client.
    /// </summary>
    [ViewVariables]
    public Color? OldColor;
}

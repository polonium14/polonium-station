namespace Content.Shared._Polonium.PdaApps;

/// <summary>
/// A card that replaces the built-in memory of the PDA it's put into.
/// </summary>
[RegisterComponent, Access(typeof(PdaMemorySystem))]
public sealed partial class PdaMemoryCardComponent : Component
{
    /// <summary>
    /// Memory of the PDA with this card, in MB.
    /// </summary>
    [DataField(required: true)]
    public int Capacity;
}

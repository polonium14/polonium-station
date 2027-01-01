using Content.Shared.EntityTable.EntitySelectors;

namespace Content.Server._Polonium.Xenobiology.Crossbreeds;

/// <summary>
/// An item that sets something up on the floor.
/// </summary>
[RegisterComponent, Access(typeof(SlimeDeployerSystem))]
public sealed partial class SlimeDeployerComponent : Component
{
    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The item goes away along with its first use.
    /// </summary>
    [DataField]
    public bool SingleUse = true;

    /// <summary>
    /// The distance to keep from every <see cref="SlimePylonComponent"/>.
    /// </summary>
    [DataField]
    public float PylonDistance;

    /// <summary>
    /// How many things this item can keep set up. The oldest one goes away to make room for another.
    /// </summary>
    [DataField]
    public int MaxPlaced = 1;

    /// <summary>
    /// What this item has set up, from the oldest. Clicking on one of these takes it down.
    /// </summary>
    [ViewVariables]
    public List<EntityUid> Placed = new();
}

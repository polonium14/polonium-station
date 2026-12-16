using Robust.Shared.GameStates;

namespace Content.Shared._Polonium.Body;

/// <summary>
/// How much low oxygen saturation muffles the sound a body hears, 0 to 1. Only its owner gets it, as the
/// client turns it into a quieter master volume.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class HypoxiaMuffleComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Level;

    public override bool SendOnlyToOwner => true;
}

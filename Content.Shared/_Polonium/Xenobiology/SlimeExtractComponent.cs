using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._Polonium.Xenobiology;

/// <summary>
/// A slime core. Injecting it with the right reagent starts one of its reactions.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SlimeExtractComponent : Component
{
    [DataField]
    public List<ProtoId<SlimeReactionPrototype>> Reactions = new();

    [DataField]
    public string Solution = "extract";

    /// <summary>
    /// How many reactions are left before the extract falls apart.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Uses = 1;
}

using Content.Shared.NPC.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._Polonium.Xenobiology.Effects;

/// <summary>
/// A status effect that makes a creature forget its factions and join other ones for a while.
/// </summary>
[RegisterComponent, Access(typeof(FactionStatusEffectSystem))]
public sealed partial class FactionStatusEffectComponent : Component
{
    [DataField(required: true)]
    public HashSet<ProtoId<NpcFactionPrototype>> Factions = new();

    /// <summary>
    /// What the creature goes back to.
    /// </summary>
    [ViewVariables]
    public HashSet<ProtoId<NpcFactionPrototype>> Original = new();
}
